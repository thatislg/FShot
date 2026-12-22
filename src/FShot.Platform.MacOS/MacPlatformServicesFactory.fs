namespace FShot.Platform.MacOS

open FShot.Core.Domain
open FShot.Platform.Abstractions.Clipboard
open FShot.Platform.Abstractions.FileExplorer
open FShot.Platform.Abstractions.Hotkeys
open FShot.Platform.Abstractions.Lifecycle
open FShot.Platform.Abstractions.Notifications
open FShot.Platform.Abstractions.Paths
open FShot.Platform.Abstractions.Platform
open FShot.Platform.Abstractions.Screen
open FShot.Platform.Abstractions.Startup
open FShot.Platform.MacOS.Capture
open FShot.Platform.MacOS.Clipboard
open FShot.Platform.MacOS.Environment
open FShot.Platform.MacOS.FileSystem
open FShot.Platform.MacOS.Hotkeys
open FShot.Platform.MacOS.Lifecycle
open FShot.Platform.MacOS.Notifications
open FShot.Platform.MacOS.Overlay
open FShot.Platform.MacOS.Paths
open FShot.Platform.MacOS.Screen
open FShot.Platform.MacOS.Startup

/// Factory tạo bộ dịch vụ nền tảng macOS.
/// Đã hoàn chỉnh toàn bộ 9 dịch vụ cốt lõi của Sub-Phase 2 (`PM2.01` → `PM2.09`);
/// các dịch vụ Capture / Screen / Hotkeys / Overlay sẽ được thay thế trong Sub-Phase 3.
module MacPlatformServicesFactory =

    /// Tạo bản ghi `PlatformServices` cho macOS.
    let create (notifications: INotificationService) : PlatformServices =
        let stub = MacBootstrapStub.create notifications
        let paths = MacPlatformPaths() :> IPlatformPaths
        let packageInfo = MacPackageInfo() :> IPackageInfo
        let fileExplorer = MacFileExplorerService() :> IFileExplorerService
        let screens = MacScreenEnumerator()
        { stub with
            Capabilities = MacEnvironmentDetector.detectCapabilities ()
            Paths = paths
            PackageInfo = packageInfo
            Screens = screens :> IScreenEnumerator
            Capture = MacCaptureService(screens) :> ICaptureService
            Clipboard = MacClipboardService() :> IClipboardService
            Hotkeys = new MacGlobalHotkeyService() :> IGlobalHotkeyService
            SingleInstance = new MacSingleInstanceService(paths.RuntimeDir) :> ISingleInstanceService
            Startup = MacStartupService(packageInfo) :> IStartupService
            FileExplorer = fileExplorer
            Notifications = MacNotificationService(packageInfo, notifications, fileExplorer) :> INotificationService
            OverlayPositioner = MacOverlayWindowPositioner(screens) :> IOverlayWindowPositioner
        }
