namespace FShot.Platform.Linux.Clipboard

open System
open System.Diagnostics
open System.Text
open Avalonia
open Avalonia.Controls
open Avalonia.Controls.ApplicationLifetimes
open Avalonia.Input
open Avalonia.Input.Platform
open FShot.Platform.Abstractions.Clipboard
open FShot.Platform.Abstractions.Platform

/// Clipboard Linux theo chiến lược hai chế độ (xem 04_04_NotificationsClipboardAndExplorer.md, mục 3.2):
/// - Khi chạy trong Daemon/GUI (có `Application.Current` + cửa sổ sống): ghi qua **Avalonia `IClipboard`**
///   (đặt `DataTransfer` với MIME `image/png`). Daemon không thoát nên Selection Owner tồn tại bền vững,
///   KHÔNG cần công cụ ngoài (`wl-copy`/`xclip`).
/// - Khi chạy One-shot CLI không có cửa sổ: fallback pipe byte vào `wl-copy` (Wayland) / `xclip` (X11)
///   để công cụ ngoài tự fork worker giữ selection sau khi CLI thoát.
/// `avaloniaClipboard` là callback trả về `IClipboard` (đọc `Application.Current` khi copy thật sự diễn ra).
type LinuxClipboardService(displayServer: DisplayServerKind, avaloniaClipboard: (unit -> IClipboard option) option) =

    let pipeToStdin (fileName: string) (args: string list) (data: byte[]) : Result<unit, ClipboardError> =
        try
            let psi = ProcessStartInfo(fileName)
            for a in args do
                psi.ArgumentList.Add(a)
            psi.RedirectStandardInput <- true
            psi.UseShellExecute <- false
            use p = Process.Start(psi)
            p.StandardInput.BaseStream.Write(data, 0, data.Length)
            p.StandardInput.BaseStream.Flush()
            p.StandardInput.Close()
            p.WaitForExit()
            Ok()
        with
        | :? System.ComponentModel.Win32Exception ->
            Error(ClipboardError.ExternalToolMissing fileName)
        | ex ->
            Error(ClipboardError.OperationFailed ex.Message)

    let imageTool () =
        match displayServer with
        | DisplayServerKind.Wayland -> ("wl-copy", [ "--type"; "image/png" ])
        | _ -> ("xclip", [ "-selection"; "clipboard"; "-t"; "image/png"; "-i" ])

    let textTool () =
        match displayServer with
        | DisplayServerKind.Wayland -> ("wl-copy", [])
        | _ -> ("xclip", [ "-selection"; "clipboard" ])

    /// Ghi bytes dưới dạng MIME qua Avalonia IClipboard (chế độ daemon/GUI).
    /// Trả về Some(Result) khi có clipboard để ghi; None khi không có cửa sổ nào (phải fallback tool ngoài).
    let tryAvaloniaSetBytes (mime: string) (bytes: byte[]) : Result<unit, ClipboardError> option =
        match avaloniaClipboard with
        | None -> None
        | Some getClip ->
            match getClip () with
            | None -> None
            | Some clip ->
                try
                    let dt = new DataTransfer()
                    let fmt = DataFormat.CreateBytesPlatformFormat(mime)
                    dt.Add(DataTransferItem.Create(fmt, bytes))
                    clip.SetDataAsync(dt).GetAwaiter().GetResult()
                    Some(Ok())
                with ex ->
                    Some(Error(ClipboardError.OperationFailed ex.Message))

    let tryAvaloniaSetText (text: string) : Result<unit, ClipboardError> option =
        match avaloniaClipboard with
        | None -> None
        | Some getClip ->
            match getClip () with
            | None -> None
            | Some clip ->
                try
                    let dt = new DataTransfer()
                    dt.Add(DataTransferItem.CreateText(text))
                    clip.SetDataAsync(dt).GetAwaiter().GetResult()
                    Some(Ok())
                with ex ->
                    Some(Error(ClipboardError.OperationFailed ex.Message))

    interface IClipboardService with
        member _.SetImagePngAsync(pngBytes, _rawResultOpt) =
            async {
                match tryAvaloniaSetBytes "image/png" pngBytes with
                | Some result -> return result
                | None ->
                    let tool, args = imageTool ()
                    return pipeToStdin tool args pngBytes
            }

        member _.SetTextAsync(text) =
            async {
                match tryAvaloniaSetText text with
                | Some result -> return result
                | None ->
                    let tool, args = textTool ()
                    let bytes = Encoding.UTF8.GetBytes(text)
                    return pipeToStdin tool args bytes
            }
