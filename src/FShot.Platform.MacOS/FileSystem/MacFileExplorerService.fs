namespace FShot.Platform.MacOS.FileSystem

open System
open System.Diagnostics
open System.IO
open FShot.Platform.Abstractions.FileExplorer

/// Tiện ích kiểm duyệt URL và gọi `/usr/bin/open` an toàn qua `ArgumentList` (không ghép chuỗi shell).
/// Xem tài liệu 01_03_PathsIpcStartupAndSystemServices.md, mục 5.
module MacOpenCommand =

    [<Literal>]
    let OpenBinary = "/usr/bin/open"

    /// Chỉ cho phép mở các scheme an toàn: `http`, `https`, `x-apple.systempreferences`.
    let isAllowedUrl (url: string) : bool =
        if String.IsNullOrWhiteSpace url then
            false
        else
            let mutable uri: Uri = null
            if not (Uri.TryCreate(url.Trim(), UriKind.Absolute, &uri)) then
                false
            else
                let scheme = uri.Scheme.ToLowerInvariant()
                match scheme with
                | "http"
                | "https" -> not (String.IsNullOrWhiteSpace uri.Host)
                | "x-apple.systempreferences" -> true
                | _ -> false

    /// Thực thi `/usr/bin/open` với `ArgumentList` (an toàn với đường dẫn có dấu cách / tiếng Việt / Nhật).
    let runOpen (args: string list) : bool =
        try
            let psi = ProcessStartInfo()
            psi.FileName <- OpenBinary
            psi.UseShellExecute <- false
            psi.CreateNoWindow <- true

            for arg in args do
                psi.ArgumentList.Add(arg)

            let proc = Process.Start(psi)
            not (isNull proc)
        with _ ->
            false

/// Triển khai `IFileExplorerService` trên macOS qua Finder (`/usr/bin/open`).
/// Xem tài liệu 01_03_PathsIpcStartupAndSystemServices.md, mục 5.
type MacFileExplorerService(runOpen: string list -> bool) =

    new() = MacFileExplorerService(MacOpenCommand.runOpen)

    interface IFileExplorerService with
        member _.OpenFolder(folderPath: string) : bool =
            if String.IsNullOrWhiteSpace folderPath || not (Directory.Exists folderPath) then
                false
            else
                runOpen [ folderPath ]

        member _.RevealFile(filePath: string) : bool =
            if String.IsNullOrWhiteSpace filePath || not (File.Exists filePath) then
                false
            else
                runOpen [ "-R"; filePath ]

        member _.OpenUrl(url: string) : bool =
            if not (MacOpenCommand.isAllowedUrl url) then
                false
            else
                runOpen [ url.Trim() ]
