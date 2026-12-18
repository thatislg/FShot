namespace FShot.Platform.Win32

open System.Diagnostics
open FShot.Platform.Abstractions.FileExplorer
open FShot.Platform.Win32.Notifications

/// Triển khai IFileExplorerService cho Windows (explorer.exe).
type Win32FileExplorerService() =
    interface IFileExplorerService with
        member _.OpenFolder(folderPath) =
            try
                let psi = ProcessStartInfo("explorer.exe", folderPath)
                psi.UseShellExecute <- true
                Process.Start(psi) |> ignore
                true
            with _ ->
                false

        member _.RevealFile(filePath) = NotificationHelper.highlightFileInExplorer filePath

        member _.OpenUrl(url) =
            try
                let psi = ProcessStartInfo(url)
                psi.UseShellExecute <- true
                Process.Start(psi) |> ignore
                true
            with _ ->
                false
