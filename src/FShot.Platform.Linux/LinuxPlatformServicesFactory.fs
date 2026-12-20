namespace FShot.Platform.Linux

open System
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

    /// Cầu nối lệnh từ D-Bus service `org.fshot.FShot` sang tầng UI.
    /// `App` đăng ký handler (marshal + dispatch sang cửa sổ/capture) khi khởi động; mặc định no-op
    /// (daemon chạy Headless/CI không có UI vẫn an toàn). Xem 06_03_WaylandOverlayAndShortcuts.md, mục 2.2.
    let mutable private commandHandler: (FShotDbusProtocol.Command -> unit) option = None

    /// `App` gọi để gắn handler xử lý lệnh D-Bus (marshal sang UI thread bên trong App).
    let setCommandHandler (f: FShotDbusProtocol.Command -> unit) =
        commandHandler <- Some f

    /// Dispatch lệnh D-Bus sang UI thread; no-op khi chưa có handler.
    let dispatchCommand (cmd: FShotDbusProtocol.Command) =
        match commandHandler with
        | Some f ->
            try
                Avalonia.Threading.Dispatcher.UIThread.InvokeAsync(Action(fun () -> f cmd)) |> ignore
            with _ -> ()
        | None -> ()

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
            // Wire Wayland: Portal Screenshot (kèm grim fallback) + GlobalShortcuts Portal hotkey (PL2.14)
            // + D-Bus service `org.fshot.FShot`. WaylandScreenEnumerator (Avalonia IScreenImpl) cung cấp
            // thông tin màn hình cho slice/crop.
            let connection = DbusConnectionManager.getConnection ()

            let captureService : ICaptureService =
                let grim = new GrimFallbackCaptureService(screens)
                match connection with
                | Ok conn ->
                    new WaylandPortalCaptureService(screens, conn, Some(grim :> ICaptureService)) :> ICaptureService
                | Error _ -> grim :> ICaptureService

            // Phím tắt toàn cục qua `org.freedesktop.portal.GlobalShortcuts` (DelegatedToDesktopPortal).
            let hotkeys = new WaylandPortalHotkeyService() :> IGlobalHotkeyService

            // D-Bus service `org.fshot.FShot` (FR-SYS-015): best-effort, không làm crash daemon khi thiếu bus.
            match connection with
            | Ok conn -> (new FShotDbusService(dispatchCommand)).Start(conn) |> ignore
            | Error _ -> ()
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
              Hotkeys = hotkeys
              SingleInstance = new UnixSocketSingleInstanceService(paths.RuntimeDir) :> ISingleInstanceService
              Startup = LinuxStartupService(paths, packageInfo) :> IStartupService
              FileExplorer = LinuxFileExplorerService() :> IFileExplorerService
              Notifications = LinuxNotificationService(Some notifications) :> INotificationService
              OverlayPositioner = X11OverlayPositioner() :> IOverlayWindowPositioner
            }

        | _ -> // Headless: giữ stub để test/CI không crash.
            LinuxBootstrapStub.create notifications
