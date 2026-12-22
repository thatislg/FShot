module FShot.Platform.MacOS.Tests.MacPlatformBootstrapTests

open Xunit
open FShot.Platform.Abstractions.Notifications
open FShot.Platform.Abstractions.Platform
open FShot.Platform.MacOS
open FShot.Platform.MacOS.Environment

type private NoopNotificationService() =
    interface INotificationService with
        member _.Show(_) = ()

[<Fact>]
let ``MacPlatformServicesFactory returns MacOS capabilities matching environment detector`` () =
    let services = MacPlatformServicesFactory.create (NoopNotificationService())
    let env = MacEnvironmentDetector.detect ()

    Assert.Equal(OsKind.MacOS, services.Capabilities.Os)
    Assert.Equal(env.DisplayServer, services.Capabilities.DisplayServer)
    Assert.Equal(not env.HasSeparateSpaces, services.Capabilities.SupportsVirtualDesktopOverlay)
    Assert.True(services.Capabilities.SupportsProgrammaticGlobalHotkeys)
    Assert.True(services.Capabilities.SupportsSystemTray)

[<Fact>]
let ``MacPlatformServicesFactory provides non-null stub services and macOS Library paths`` () =
    let services = MacPlatformServicesFactory.create (NoopNotificationService())

    Assert.NotNull(services.Paths)
    Assert.NotNull(services.PackageInfo)
    Assert.NotNull(services.Screens)
    Assert.NotNull(services.Capture)
    Assert.NotNull(services.Clipboard)
    Assert.NotNull(services.Hotkeys)
    Assert.NotNull(services.SingleInstance)
    Assert.NotNull(services.Startup)
    Assert.NotNull(services.FileExplorer)
    Assert.NotNull(services.Notifications)
    Assert.NotNull(services.OverlayPositioner)
    Assert.Contains("Library", services.Paths.ConfigDir)
    Assert.Contains("Library", services.Paths.CacheDir)
    Assert.Contains("Library", services.Paths.LogDir)

[<Fact>]
let ``MacNative shim loads and reports expected ABI version`` () =
    Assert.Equal(1, MacNative.getShimVersion ())
    Assert.Equal("1.0.0", MacNative.getShimVersionString ())
