namespace FShot.Platform.MacOS

open System
open System.IO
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
open FShot.Platform.Common.Capture

/// Bootstrap stub cho macOS — chỉ để thông luồng biên dịch sớm và chạy smoke test.
/// Các Sub-Phase 2 & 3 (PM2.xx, PM3.xx) sẽ lần lượt thay thế bằng backend macOS thật.
module MacBootstrapStub =

    let private home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)

    type private StubScreens() =
        interface IScreenEnumerator with
            member _.GetScreens() = []
            member _.GetVirtualScreenBounds() =
                { X = 0.0; Y = 0.0; Width = 1920.0; Height = 1080.0 }
            member _.TryGetScreenAtCursor() = None

    type private NoopClipboard() =
        interface IClipboardService with
            member _.SetImagePngAsync(_, _) =
                async { return Error(ClipboardError.OperationFailed "Not implemented on macOS bootstrap") }
            member _.SetTextAsync(_) =
                async { return Error(ClipboardError.OperationFailed "Not implemented on macOS bootstrap") }

    type private NoopHotkeys() =
        interface IGlobalHotkeyService with
            member _.Start(_, _) =
                HotkeyRegistrationStatus.UnsupportedByEnvironment "Not implemented on macOS bootstrap"
            member _.UpdateBindings(_) =
                HotkeyRegistrationStatus.UnsupportedByEnvironment "Not implemented on macOS bootstrap"
            member _.Stop() = ()
            member _.Dispose() = ()

    type private NoopSingleInstance() =
        interface ISingleInstanceService with
            member _.Enforce(_, _, _, _) = SingleInstanceResult.MultipleAllowed

    type private NoopStartup() =
        interface IStartupService with
            member _.IsEnabledAsync() = async { return false }
            member _.SetEnabledAsync(_) = async { return Ok false }

    type private NoopFileExplorer() =
        interface IFileExplorerService with
            member _.OpenFolder(_) = false
            member _.RevealFile(_) = false
            member _.OpenUrl(_) = false

    type private NoopOverlayPositioner() =
        interface IOverlayWindowPositioner with
            member _.ApplyVirtualBounds(_, _, _, _) = ()

    type private StubMacPaths() =
        let appSupportDir = Path.Combine(home, "Library", "Application Support", "FShot")

        interface IPlatformPaths with
            member _.ConfigDir = appSupportDir

            member _.ConfigFile = Path.Combine(appSupportDir, "config.json")

            member _.CacheDir = Path.Combine(home, "Library", "Caches", "FShot")

            member _.LogDir = Path.Combine(home, "Library", "Logs", "FShot")

            member _.RuntimeDir = Path.Combine(Path.GetTempPath(), "fshot")

            member _.GetDefaultPicturesDir() = Path.Combine(home, "Pictures")

            member _.GetFlameshotIniCandidates() =
                [
                  Path.Combine(home, ".config", "flameshot", "flameshot.ini")
                  Path.Combine(home, "Library", "Preferences", "flameshot", "flameshot.ini")
                ]

    type private StubMacPackageInfo() =
        interface IPackageInfo with
            member _.PackagingKind = PackagingKind.Unpackaged
            member _.IsSandboxed = false
            member _.DisplayVersion = "1.1.0"

    /// Factory tạo bộ dịch vụ nền tảng bootstrap (stub) cho macOS.
    let create (notifications: INotificationService) : PlatformServices =
        let screens = StubScreens() :> IScreenEnumerator
        {
          Capabilities =
            {
              Os = OsKind.MacOS
              DisplayServer = DisplayServerKind.Quartz
              SupportsProgrammaticGlobalHotkeys = false
              SupportsVirtualDesktopOverlay = true
              SupportsSystemTray = false
              RequiresExternalShortcutSetupHint = false
            }
          Paths = StubMacPaths() :> IPlatformPaths
          PackageInfo = StubMacPackageInfo() :> IPackageInfo
          Screens = screens
          Capture = new StubCaptureService(screens) :> ICaptureService
          Clipboard = NoopClipboard() :> IClipboardService
          Hotkeys = new NoopHotkeys() :> IGlobalHotkeyService
          SingleInstance = NoopSingleInstance() :> ISingleInstanceService
          Startup = NoopStartup() :> IStartupService
          FileExplorer = NoopFileExplorer() :> IFileExplorerService
          Notifications = notifications
          OverlayPositioner = NoopOverlayPositioner() :> IOverlayWindowPositioner
        }
