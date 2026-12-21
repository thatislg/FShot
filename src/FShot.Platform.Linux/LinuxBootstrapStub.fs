namespace FShot.Platform.Linux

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

/// Bootstrap stub cho Linux — chỉ để thông luồng biên dịch `FShot.UI` và chạy headless test.
/// Sub-Phase 2 (PL2.xx) sẽ thay bằng backend X11/Wayland thật (XShm, D-Bus Portal...).
module LinuxBootstrapStub =

    let private home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)

    let private xdgDir (envVar: string) (fallback: string) =
        match Environment.GetEnvironmentVariable(envVar) with
        | null
        | "" -> Path.Combine(home, fallback)
        | s -> s

    type private StubScreens() =
        interface IScreenEnumerator with
            member _.GetScreens() = []
            member _.GetVirtualScreenBounds() =
                { X = 0.0; Y = 0.0; Width = 1920.0; Height = 1080.0 }
            member _.TryGetScreenAtCursor() = None

    type private NoopClipboard() =
        interface IClipboardService with
            member _.SetImagePngAsync(_, _) =
                async { return Error(ClipboardError.OperationFailed "Not implemented on Linux bootstrap") }
            member _.SetTextAsync(_) =
                async { return Error(ClipboardError.OperationFailed "Not implemented on Linux bootstrap") }

    type private NoopHotkeys() =
        interface IGlobalHotkeyService with
            member _.Start(_, _) =
                HotkeyRegistrationStatus.UnsupportedByEnvironment "Not implemented on Linux bootstrap"
            member _.UpdateBindings(_) =
                HotkeyRegistrationStatus.UnsupportedByEnvironment "Not implemented on Linux bootstrap"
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

    type private LinuxPaths() =
        interface IPlatformPaths with
            member _.ConfigDir =
                Path.Combine(xdgDir "XDG_CONFIG_HOME" ".config", "FShot")

            member _.ConfigFile =
                Path.Combine(xdgDir "XDG_CONFIG_HOME" ".config", "FShot", "config.json")

            member _.CacheDir =
                Path.Combine(xdgDir "XDG_CACHE_HOME" ".cache", "FShot")

            member _.LogDir =
                Path.Combine(xdgDir "XDG_STATE_HOME" ".local/state", "FShot", "logs")

            member _.RuntimeDir =
                match Environment.GetEnvironmentVariable("XDG_RUNTIME_DIR") with
                | null
                | "" -> Path.Combine(Path.GetTempPath(), "fshot")
                | s -> Path.Combine(s, "fshot")

            member _.GetDefaultPicturesDir() =
                Path.Combine(home, "Pictures")

            member _.GetFlameshotIniCandidates() =
                [
                  Path.Combine(xdgDir "XDG_CONFIG_HOME" ".config", "flameshot", "flameshot.ini")
                  Path.Combine(home, ".var", "app", "org.flameshot.Flameshot", "config", "flameshot", "flameshot.ini")
                ]

    type private LinuxPackageInfo() =
        interface IPackageInfo with
            member _.PackagingKind = PackagingKind.Unpackaged
            member _.IsSandboxed = false
            member _.DisplayVersion = "1.0.1"

    /// Factory tạo bộ dịch vụ nền tảng bootstrap cho Linux.
    let create (notifications: INotificationService) : PlatformServices =
        let screens = StubScreens() :> IScreenEnumerator
        {
          Capabilities =
            {
              Os = OsKind.Linux
              DisplayServer = DisplayServerKind.Headless
              SupportsProgrammaticGlobalHotkeys = false
              SupportsVirtualDesktopOverlay = true
              SupportsSystemTray = false
              RequiresExternalShortcutSetupHint = true
            }
          Paths = LinuxPaths() :> IPlatformPaths
          PackageInfo = LinuxPackageInfo() :> IPackageInfo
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
