namespace FShot.Platform.Linux

open Avalonia
open Avalonia.Controls.ApplicationLifetimes
open FShot.Core.Domain
open FShot.Core.Geometry
open FShot.Platform.Abstractions.Screen
open FShot.Platform.Abstractions.Clipboard
open FShot.Platform.Abstractions.Hotkeys
open FShot.Platform.Abstractions.Lifecycle
open FShot.Platform.Abstractions.Paths
open FShot.Platform.Abstractions.Startup
open FShot.Platform.Abstractions.Notifications
open FShot.Platform.Abstractions.FileExplorer
open FShot.Platform.Abstractions.Platform
open FShot.Platform.Linux.Environment
open FShot.Platform.Linux.Paths
open FShot.Platform.Linux.Lifecycle
open FShot.Platform.Linux.Startup
open FShot.Platform.Linux.FileSystem
open FShot.Platform.Linux.Notifications
open FShot.Platform.Linux.Clipboard
open FShot.Platform.Linux.X11
open FShot.Platform.Linux.Wayland
open FShot.Platform.Linux.Dbus

/// Factory tạo bộ dịch vụ nền tảng Linux THẬT theo display server đang chạy.
/// Thay thế `LinuxBootstrapStub.create` (ảnh giả) để UI chạy & test được trên X11 ngay.
/// Wayland được wire tối thiểu (hoàn thiện ở BƯỚC 3 + PL2.14); Headless giữ stub cho CI/test.
module LinuxPlatformServicesFactory =

    /// Callback trả về `Avalonia.Input.Platform.IClipboard` khi app GUI/daemon đang sống.
    /// Đọc `Application.Current` (nếu chạy daemon, dùng MainWindow) để lấy clipboard Avalonia.
    /// Trả None khi headless CLI (không có Avalonia Application / cửa sổ) — buộc fallback tool ngoài.
    let private tryAvaloniaClipboard () : Avalonia.Input.Platform.IClipboard option =
        try
            let app = Application.Current
            if isNull app then
                None
            else
                match app.ApplicationLifetime with
                | :? IClassicDesktopStyleApplicationLifetime as desktop ->
                    if not (isNull desktop.MainWindow) then
                        Some desktop.MainWindow.Clipboard
                    else
                        desktop.Windows
                        |> Seq.tryHead
                        |> Option.map (fun w -> w.Clipboard)
                | _ -> None
        with _ ->
            None

    /// Phím tắt no-op tạm cho Wayland — chưa có GlobalShortcuts Portal / D-Bus service (PL2.14).
    type private NoopHotkeys() =
        interface IGlobalHotkeyService with
            member _.Start(_, _) =
                HotkeyRegistrationStatus.UnsupportedByEnvironment "Wayland hotkey chưa triển khai (PL2.14)"
            member _.UpdateBindings(_) =
                HotkeyRegistrationStatus.UnsupportedByEnvironment "Wayland hotkey chưa triển khai (PL2.14)"
            member _.Stop() = ()
            member _.Dispose() = ()

    let create (notifications: INotificationService) : PlatformServices =
        let displayServer = LinuxSessionDetector.detect().DisplayServer

        match displayServer with
        | DisplayServerKind.X11 ->
            let screens = X11ScreenEnumerator() :> IScreenEnumerator
            let paths = LinuxPlatformPaths() :> IPlatformPaths
            let packageInfo = LinuxPackageInfo() :> IPackageInfo
            {
              Capabilities =
                {
                  Os = OsKind.Linux
                  DisplayServer = DisplayServerKind.X11
                  SupportsProgrammaticGlobalHotkeys = true
                  SupportsVirtualDesktopOverlay = true
                  SupportsSystemTray = false
                  RequiresExternalShortcutSetupHint = false
                }
              Paths = paths
              PackageInfo = packageInfo
              Screens = screens
              Capture = X11CaptureService(screens) :> ICaptureService
              Clipboard = LinuxClipboardService(displayServer, Some tryAvaloniaClipboard) :> IClipboardService
              Hotkeys = new X11GlobalHotkeyService() :> IGlobalHotkeyService
              SingleInstance = new UnixSocketSingleInstanceService(paths.RuntimeDir) :> ISingleInstanceService
              Startup = LinuxStartupService(paths, packageInfo) :> IStartupService
              FileExplorer = LinuxFileExplorerService() :> IFileExplorerService
              Notifications = LinuxNotificationService(Some notifications) :> INotificationService
              OverlayPositioner = X11OverlayPositioner() :> IOverlayWindowPositioner
            }

        | DisplayServerKind.Wayland ->
            let screens = WaylandScreenEnumerator() :> IScreenEnumerator
            let paths = LinuxPlatformPaths() :> IPlatformPaths
            let packageInfo = LinuxPackageInfo() :> IPackageInfo
            // Wire tối thiểu: Portal Screenshot (kèm grim fallback) + overlay no-op FullScreen + hotkey no-op.
            // WaylandScreenEnumerator (Avalonia IScreenImpl) cung cấp thông tin màn hình cho slice/crop.
            let captureService : ICaptureService =
                let grim = new GrimFallbackCaptureService(screens)
                match DbusConnectionManager.getConnection () with
                | Ok connection ->
                    new WaylandPortalCaptureService(screens, connection, Some(grim :> ICaptureService)) :> ICaptureService
                | Error _ -> grim :> ICaptureService
            {
              Capabilities =
                {
                  Os = OsKind.Linux
                  DisplayServer = DisplayServerKind.Wayland
                  SupportsProgrammaticGlobalHotkeys = false
                  SupportsVirtualDesktopOverlay = true
                  SupportsSystemTray = false
                  RequiresExternalShortcutSetupHint = true
                }
              Paths = paths
              PackageInfo = packageInfo
              Screens = screens
              Capture = captureService
              Clipboard = LinuxClipboardService(displayServer, Some tryAvaloniaClipboard) :> IClipboardService
              Hotkeys = new NoopHotkeys() :> IGlobalHotkeyService
              SingleInstance = new UnixSocketSingleInstanceService(paths.RuntimeDir) :> ISingleInstanceService
              Startup = LinuxStartupService(paths, packageInfo) :> IStartupService
              FileExplorer = LinuxFileExplorerService() :> IFileExplorerService
              Notifications = LinuxNotificationService(Some notifications) :> INotificationService
              OverlayPositioner = X11OverlayPositioner() :> IOverlayWindowPositioner
            }

        | _ -> // Headless: giữ stub để test/CI không crash.
            LinuxBootstrapStub.create notifications
