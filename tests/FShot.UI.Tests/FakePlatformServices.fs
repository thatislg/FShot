namespace FShot.UI.Tests

open System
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
open FShot.UI

/// Bộ dịch vụ nền tảng giả (platform-agnostic) cho headless UI test.
/// Cho phép các window/component truy cập PlatformRuntime.current() mà không failwith.
module FakePlatformServices =

    type private FakeScreens() =
        interface IScreenEnumerator with
            member _.GetScreens() =
                [
                  {
                    Index = 0
                    Name = "DISPLAY1"
                    IsPrimary = true
                    VirtualBounds = { X = 0.0; Y = 0.0; Width = 1920.0; Height = 1080.0 }
                    PhysicalBounds = { X = 0.0; Y = 0.0; Width = 1920.0; Height = 1080.0 }
                    ScaleFactor = ScaleFactor.Create 1.0
                  }
                ]
            member _.GetVirtualScreenBounds() =
                { X = 0.0; Y = 0.0; Width = 1920.0; Height = 1080.0 }
            member _.TryGetScreenAtCursor() = None

    type private NoopClipboard() =
        interface IClipboardService with
            member _.SetImagePngAsync(_, _) = async { return Ok() }
            member _.SetTextAsync(_) = async { return Ok() }

    type private NoopHotkeys() =
        interface IGlobalHotkeyService with
            member _.Start(_, _) = HotkeyRegistrationStatus.UnsupportedByEnvironment "test"
            member _.UpdateBindings(_) = HotkeyRegistrationStatus.UnsupportedByEnvironment "test"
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

    type private FakePaths() =
        interface IPlatformPaths with
            member _.ConfigDir = System.IO.Path.GetTempPath()
            member _.ConfigFile = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "config.json")
            member _.CacheDir = System.IO.Path.GetTempPath()
            member _.LogDir = System.IO.Path.GetTempPath()
            member _.RuntimeDir = System.IO.Path.GetTempPath()
            member _.GetDefaultPicturesDir() = System.IO.Path.GetTempPath()
            member _.GetFlameshotIniCandidates() = []

    type private FakePackageInfo() =
        interface IPackageInfo with
            member _.PackagingKind = PackagingKind.Unpackaged
            member _.IsSandboxed = false
            member _.DisplayVersion = "1.0.0"

    type private NoopNotifications() =
        interface INotificationService with
            member _.Show(_) = ()

    /// Khởi tạo PlatformRuntime với bộ dịch vụ giả.
    let initialize () =
        let screens = FakeScreens() :> IScreenEnumerator
        let services =
            {
              Capabilities =
                {
                  Os = OsKind.Linux
                  DisplayServer = DisplayServerKind.Headless
                  SupportsProgrammaticGlobalHotkeys = false
                  SupportsVirtualDesktopOverlay = true
                  SupportsSystemTray = false
                  RequiresExternalShortcutSetupHint = false
                }
              Paths = FakePaths() :> IPlatformPaths
              PackageInfo = FakePackageInfo() :> IPackageInfo
              Screens = screens
              Capture = new StubCaptureService(screens) :> ICaptureService
              Clipboard = NoopClipboard() :> IClipboardService
              Hotkeys = new NoopHotkeys() :> IGlobalHotkeyService
              SingleInstance = NoopSingleInstance() :> ISingleInstanceService
              Startup = NoopStartup() :> IStartupService
              FileExplorer = NoopFileExplorer() :> IFileExplorerService
              Notifications = NoopNotifications() :> INotificationService
              OverlayPositioner = NoopOverlayPositioner() :> IOverlayWindowPositioner
            }
        PlatformRuntime.initialize services
