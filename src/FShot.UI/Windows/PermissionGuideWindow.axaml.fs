namespace FShot.UI.Windows

open System.Diagnostics
open Avalonia.Controls
open Avalonia.Interactivity
open Avalonia.Markup.Xaml
open Avalonia.Threading
open FShot.UI
open FShot.UI.Localization
open FShot.UI.Logging

/// Hộp thoại hướng dẫn cấp quyền Ghi màn hình (Screen Recording) trên macOS.
type PermissionGuideWindow() as this =
    inherit Window()

    let resetCommand = "tccutil reset ScreenCapture org.fshot.FShot"
    let settingsUrl = "x-apple.systempreferences:com.apple.preference.security?Privacy_ScreenCapture"
    let mutable statusText: TextBlock option = None

    do
        this.InitializeComponent()

    member private this.InitializeComponent() =
        AvaloniaXamlLoader.Load(this)
        statusText <- Some (this.FindControl<TextBlock>("StatusText"))

    member private this.OnOpenSettingsClick(_sender: obj, _e: RoutedEventArgs) =
        try
            let psi = ProcessStartInfo(settingsUrl)
            psi.UseShellExecute <- true
            Process.Start(psi) |> ignore
            FShotLog.write "[PermissionGuide] Opened macOS Screen Recording settings"
        with ex ->
            FShotLog.writeEx "[PermissionGuide] Failed to open System Settings" ex

    member private this.OnCopyCommandClick(_sender: obj, _e: RoutedEventArgs) =
        async {
            try
                let! _ = PlatformRuntime.current().Clipboard.SetTextAsync(resetCommand)
                Dispatcher.UIThread.Post(fun () ->
                    statusText |> Option.iter (fun tb ->
                        tb.Text <- Localizer.get "macPermission.copied"
                        tb.IsVisible <- true)
                )
            with ex ->
                FShotLog.writeEx "[PermissionGuide] Failed to copy reset command" ex
        } |> Async.Start

    member private this.OnCloseClick(_sender: obj, _e: RoutedEventArgs) =
        this.Close()
