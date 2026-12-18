namespace FShot.UI.Windows

open Avalonia
open Avalonia.Controls
open Avalonia.Interactivity
open Avalonia.Markup.Xaml
open FShot.Platform.Abstractions.Platform
open FShot.UI
open FShot.UI.Localization

/// Cửa sổ "Thông tin & Phím tắt" hiển thị phiên bản F-Shot và cheat sheet phím tắt.
/// Xem tài liệu 10_05_TrayIcon.md, mục 4.
type AboutWindow() as this =
    inherit Window()

    do
        this.InitializeComponent()
        this.ConfigureWindow()

    member private this.InitializeComponent() =
        AvaloniaXamlLoader.Load(this)

    member private this.ConfigureWindow() =
        this.WindowState <- WindowState.Normal
        this.ShowInTaskbar <- false
        this.Topmost <- true
        this.ShowVersion()

    /// Mô tả môi trường runtime đang chạy (vd "Linux (Wayland)", "Linux (X11)", "Windows").
    static member DescribeRuntime(cap: PlatformCapabilities) : string =
        match cap.Os with
        | OsKind.Windows -> "Windows"
        | OsKind.Linux ->
            match cap.DisplayServer with
            | DisplayServerKind.Wayland -> "Linux (Wayland)"
            | DisplayServerKind.X11 -> "Linux (X11)"
            | _ -> "Linux"
        | OsKind.MacOS -> "macOS"

    /// Hiển thị "Phiên bản x.y.z" theo version thật của bản đang chạy, tự đổi theo ngôn ngữ.
    member private this.ShowVersion() =
        match this.FindControl<TextBlock>("VersionText") with
        | null -> ()
        | textBlock ->
            let version = PlatformRuntime.current().PackageInfo.DisplayVersion
            let runtime = AboutWindow.DescribeRuntime(PlatformRuntime.current().Capabilities)
            let args = [| box (sprintf "%s • %s" version runtime) |]
            textBlock.Text <- Localizer.text "about.version" args
            Localizer.track textBlock TextBlock.TextProperty "about.version" args

    member private this.OnCloseClick(_: obj, _: RoutedEventArgs) =
        this.Close()
