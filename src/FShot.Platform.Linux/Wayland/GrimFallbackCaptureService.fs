namespace FShot.Platform.Linux.Wayland

open System
open System.Diagnostics
open System.IO
open FShot.Core.Domain
open FShot.Core.Geometry
open FShot.Platform.Abstractions.Screen

/// Fallback chụp màn hình trên compositor wlroots (Sway/Hyprland/River/Wayfire) bằng tiện ích `grim`
/// giao thức `wlr-screencopy-unstable-v1`. Xuất PPM thẳng ra stdout vào RAM (không chạm đĩa).
/// Xem tài liệu 06_02_WaylandCaptureAndScreenMapping.md, mục 1.2.
type GrimFallbackCaptureService(screens: IScreenEnumerator) =

    /// Kiểm tra `grim` có trong PATH không.
    let isGrimAvailable () =
        try
            let psi = ProcessStartInfo("grim", "-h")
            psi.RedirectStandardOutput <- true
            psi.RedirectStandardError <- true
            psi.UseShellExecute <- false
            use p = Process.Start(psi)
            p.WaitForExit()
            true
        with :? ComponentModel.Win32Exception -> false

    /// Giải mã header PPM (P6, binary) và trích xuất Pixels BGRA + kích thước.
    let decodePpm (data: byte[]) : Result<byte[] * int * int, CaptureError> =
        // PPM P6: "P6\n<width> <height>\n255\n<pixel data RGB...>"
        let readToken (start: int) =
            let mutable i = start
            while i < data.Length && (data[i] = 0x20uy || data[i] = 0x0Auy || data[i] = 0x0Duy || data[i] = 0x09uy) do
                i <- i + 1
            let beginTok = i
            while i < data.Length && data[i] <> 0x20uy && data[i] <> 0x0Auy && data[i] <> 0x0Duy && data[i] <> 0x09uy do
                i <- i + 1
            System.Text.Encoding.ASCII.GetString(data, beginTok, i - beginTok), i

        if data.Length < 3 || data[0] <> byte 'P' || data[1] <> byte '6' then
            Error(CaptureError.Unknown "grim output không phải PPM P6")
        else
            let _, p1 = readToken 0
            let widthStr, p2 = readToken p1
            let heightStr, p3 = readToken p2
            let _, p4 = readToken p3
            // Sau maxval có đúng 1 ký tự whitespace rồi mới tới pixel data.
            let dataStart =
                if p4 < data.Length && (data[p4] = 0x0Auy || data[p4] = 0x0Duy || data[p4] = 0x20uy) then p4 + 1
                else p4
            match Int32.TryParse widthStr, Int32.TryParse heightStr with
            | (true, w), (true, h) ->
                let pixelCount = w * h
                let dataLen = data.Length - dataStart
                if dataLen < pixelCount * 3 then
                    Error(CaptureError.Unknown "dữ liệu PPM thiếu pixel")
                else
                    // Chuyển RGB → BGRA (thêm alpha 0xFF).
                    let pixels = Array.zeroCreate<byte> (pixelCount * 4)
                    for i in 0 .. pixelCount - 1 do
                        let src = dataStart + i * 3
                        pixels[i * 4 + 0] <- data[src + 2] // B
                        pixels[i * 4 + 1] <- data[src + 1] // G
                        pixels[i * 4 + 2] <- data[src + 0] // R
                        pixels[i * 4 + 3] <- 0xFFuy
                    Ok(pixels, w, h)
            | _ -> Error(CaptureError.Unknown "header PPM sai kích thước")

    /// Chạy `grim` và đọc toàn bộ stdout (PPM) vào RAM.
    let runGrim (args: string list) : Result<byte[] * int * int, CaptureError> =
        try
            let psi = ProcessStartInfo("grim")
            for a in args do
                psi.ArgumentList.Add(a)
            psi.RedirectStandardOutput <- true
            psi.RedirectStandardError <- true
            psi.UseShellExecute <- false
            use p = Process.Start(psi)
            use ms = new MemoryStream()
            p.StandardOutput.BaseStream.CopyTo(ms)
            p.WaitForExit()
            if p.ExitCode <> 0 then
                Error(CaptureError.Unknown(sprintf "grim exit code %d" p.ExitCode))
            else
                let data = ms.ToArray()
                decodePpm data
        with
        | :? ComponentModel.Win32Exception -> Error(CaptureError.CaptureApiNotAvailable)
        | ex -> Error(CaptureError.Unknown ex.Message)

    /// Chụp và tạo CaptureResult (dùng VirtualBounds + scale 1.0, như X11 fallback).
    let capture (outputArg: string list) (bounds: Rect) (scale: ScaleFactor) (screenIndex: int) : Result<CaptureResult, CaptureError> =
        if not (isGrimAvailable ()) then
            Error CaptureError.CaptureApiNotAvailable
        else
            match runGrim outputArg with
            | Error e -> Error e
            | Ok (pixels, w, h) ->
                Ok {
                    Pixels = pixels
                    Width = w
                    Height = h
                    Stride = w * 4
                    PixelFormat = PixelFormat.Bgra32
                    VirtualBounds = bounds
                    ScaleFactor = scale
                    ScreenIndex = screenIndex
                }

    interface ICaptureService with
        member _.CaptureScreenAsync(screenIndex) =
            async {
                match screens.GetScreens() |> List.tryFind (fun s -> s.Index = screenIndex) with
                | Some screen ->
                    return capture [ "-o"; screen.Name; "-t"; "ppm"; "-" ] screen.VirtualBounds screen.ScaleFactor screenIndex
                | None -> return Error(CaptureError.ScreenNotFound screenIndex)
            }

        member _.CaptureCursorScreenAsync() =
            async {
                match screens.TryGetScreenAtCursor() with
                | Some screen ->
                    return capture [ "-o"; screen.Name; "-t"; "ppm"; "-" ] screen.VirtualBounds screen.ScaleFactor screen.Index
                | None -> return Error CaptureError.CaptureApiNotAvailable
            }

        member _.CaptureVirtualScreenAsync() =
            async {
                let bounds = screens.GetVirtualScreenBounds()
                if bounds.Width <= 0.0 || bounds.Height <= 0.0 then
                    return Error CaptureError.SurfaceIsEmpty
                else
                    return capture [ "-t"; "ppm"; "-" ] bounds (ScaleFactor.Create 1.0) 0
            }

        member this.CaptureAllScreensAsync() =
            async {
                let allScreens = screens.GetScreens()
                if List.isEmpty allScreens then
                    return Error CaptureError.SurfaceIsEmpty
                else
                    let results = ResizeArray<CaptureResult>()
                    let mutable firstErr: CaptureError option = None
                    for s in allScreens do
                        if firstErr.IsNone then
                            let! res = (this :> ICaptureService).CaptureScreenAsync s.Index
                            match res with
                            | Ok r -> results.Add(r)
                            | Error e -> firstErr <- Some e
                    match firstErr with
                    | Some e -> return Error e
                    | None -> return Ok (Seq.toList results)
            }
