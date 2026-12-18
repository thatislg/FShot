namespace FShot.Platform.Win32

open FShot.Core.Domain
open FShot.Platform.Abstractions.Screen
open FShot.Platform.Abstractions.Clipboard
open FShot.Platform.Abstractions.Hotkeys
open FShot.Platform.Abstractions.Lifecycle
open FShot.Platform.Abstractions.Paths
open FShot.Platform.Abstractions.Startup
open FShot.Platform.Abstractions.Notifications
open FShot.Platform.Abstractions.FileExplorer
open FShot.Platform.Abstractions.Platform
open FShot.Platform.Win32.Capture

/// Factory tạo bộ dịch vụ nền tảng hoàn chỉnh cho Windows.
/// `notifications` do tầng UI cung cấp (Avalonia NotificationWindow).
module Win32PlatformServices =

    let create (notifications: INotificationService) : PlatformServices =
        let captureService = CompositeCaptureService() :> ICaptureService

        {
          Capabilities =
            {
              Os = OsKind.Windows
              DisplayServer = DisplayServerKind.Win32Desktop
              SupportsProgrammaticGlobalHotkeys = true
              SupportsVirtualDesktopOverlay = true
              SupportsSystemTray = true
              RequiresExternalShortcutSetupHint = false
            }
          Paths = Win32PlatformPaths() :> IPlatformPaths
          PackageInfo = Win32PackageInfo() :> IPackageInfo
          Screens = Win32ScreenEnumerator() :> IScreenEnumerator
          Capture = captureService
          Clipboard = Win32ClipboardService() :> IClipboardService
          Hotkeys = new Win32GlobalHotkeyService() :> IGlobalHotkeyService
          SingleInstance = Win32SingleInstanceService() :> ISingleInstanceService
          Startup = Win32StartupService() :> IStartupService
          FileExplorer = Win32FileExplorerService() :> IFileExplorerService
          Notifications = notifications
          OverlayPositioner = Win32OverlayPositioner() :> IOverlayWindowPositioner
        }
