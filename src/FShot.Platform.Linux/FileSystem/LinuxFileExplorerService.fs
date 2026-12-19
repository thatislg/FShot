namespace FShot.Platform.Linux.FileSystem

open System
open System.Diagnostics
open System.IO
open FShot.Platform.Abstractions.FileExplorer
open Tmds.DBus.Protocol

/// Mở thư mục / URL bằng `xdg-open`, highlight file bằng D-Bus `org.freedesktop.FileManager1`.
/// Xem tài liệu 04_04_NotificationsClipboardAndExplorer.md, mục 2.
type LinuxFileExplorerService() =

    let runXdgOpen (target: string) : bool =
        try
            let psi = ProcessStartInfo("xdg-open")
            psi.ArgumentList.Add(target)
            psi.UseShellExecute <- false
            Process.Start(psi) |> ignore
            true
        with _ ->
            false

    /// Gọi D-Bus FileManager1.ShowItems(uris: as, startupId: s) để mở thư mục và bôi sáng file.
    let revealViaFileManager1 (filePath: string) : bool =
        let uri = "file://" + filePath
        try
            use connection = new DBusConnection(DBusAddress.Session)
            connection.ConnectAsync().GetAwaiter().GetResult()

            let writer = connection.GetMessageWriter()
            writer.WriteMethodCallHeader(
                "org.freedesktop.FileManager1",
                "/org/freedesktop/FileManager1",
                "org.freedesktop.FileManager1",
                "ShowItems",
                "ass",
                MessageFlags.None)
            writer.WriteArray([| uri |])
            writer.WriteString("")

            let message = writer.CreateMessage()
            connection.CallMethodAsync(message).GetAwaiter().GetResult()
            true
        with _ ->
            false

    interface IFileExplorerService with
        member _.OpenFolder(folderPath) = runXdgOpen folderPath

        member _.RevealFile(filePath) =
            if revealViaFileManager1 filePath then true
            else
                let dir = Path.GetDirectoryName(filePath)
                if String.IsNullOrEmpty dir then false else runXdgOpen dir

        member _.OpenUrl(url) = runXdgOpen url
