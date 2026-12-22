module FShot.Platform.MacOS.Tests.MacEnvironmentDetectorTests

open System
open System.Runtime.InteropServices
open Xunit
open FShot.Platform.Abstractions.Platform
open FShot.Platform.MacOS.Environment

[<Theory>]
[<InlineData("/Applications/FShot.app/Contents/MacOS/FShot", true)>]
[<InlineData("/Users/dev/build/My App.app/Contents/MacOS/fshot-cli", true)>]
[<InlineData("/Applications/FShot.APP/contents/macos/FShot", true)>]
[<InlineData("/usr/local/bin/FShot", false)>]
[<InlineData("/tmp/FShot.app.bak/Contents/MacOS/FShot", false)>]
[<InlineData("/Applications/FShot.app/Contents/MacOS/", false)>]
[<InlineData("/Applications/.app/Contents/MacOS/FShot", false)>]
[<InlineData("", false)>]
let ``isAppBundlePath detects app bundle executable layout`` (path: string, expected: bool) =
    Assert.Equal(expected, MacEnvironmentDetector.isAppBundlePath path)

[<Fact>]
let ``isSandboxedFromEnv handles empty, whitespace and populated container id`` () =
    Assert.False(MacEnvironmentDetector.isSandboxedFromEnv null)
    Assert.False(MacEnvironmentDetector.isSandboxedFromEnv "")
    Assert.False(MacEnvironmentDetector.isSandboxedFromEnv "   ")
    Assert.True(MacEnvironmentDetector.isSandboxedFromEnv "/Users/me/Library/Containers/org.fshot.FShot/Data")

[<Fact>]
let ``resolveHasSeparateSpaces matches macOS spans-displays semantics`` () =
    Assert.True(MacEnvironmentDetector.resolveHasSeparateSpaces None)
    Assert.True(MacEnvironmentDetector.resolveHasSeparateSpaces (Some false))
    Assert.False(MacEnvironmentDetector.resolveHasSeparateSpaces (Some true))

[<Fact>]
let ``resolveDisplayServer returns Quartz for GUI session and Headless otherwise`` () =
    Assert.Equal(DisplayServerKind.Quartz, MacEnvironmentDetector.resolveDisplayServer true)
    Assert.Equal(DisplayServerKind.Headless, MacEnvironmentDetector.resolveDisplayServer false)

[<Fact>]
let ``toPlatformCapabilities maps separate Spaces and GUI session accurately`` () =
    let separateSpacesInfo =
        MacEnvironmentDetector.detectWith
            (Version(14, 5, 0))
            Architecture.Arm64
            "/Applications/FShot.app/Contents/MacOS/FShot"
            "container-123"
            true
            true

    Assert.Equal(Version(14, 5, 0), separateSpacesInfo.MacOsVersion)
    Assert.Equal(Architecture.Arm64, separateSpacesInfo.Architecture)
    Assert.True(separateSpacesInfo.IsAppBundle)
    Assert.True(separateSpacesInfo.IsSandboxed)
    Assert.True(separateSpacesInfo.HasSeparateSpaces)
    Assert.Equal(DisplayServerKind.Quartz, separateSpacesInfo.DisplayServer)

    let separateCaps = MacEnvironmentDetector.toPlatformCapabilities separateSpacesInfo
    Assert.Equal(OsKind.MacOS, separateCaps.Os)
    Assert.Equal(DisplayServerKind.Quartz, separateCaps.DisplayServer)
    Assert.True(separateCaps.SupportsProgrammaticGlobalHotkeys)
    Assert.False(separateCaps.SupportsVirtualDesktopOverlay)
    Assert.True(separateCaps.SupportsSystemTray)
    Assert.False(separateCaps.RequiresExternalShortcutSetupHint)

    let spannedInfo =
        MacEnvironmentDetector.detectWith
            (Version(13, 6, 0))
            Architecture.X64
            "/usr/local/bin/fshot"
            ""
            false
            false

    Assert.Equal(Architecture.X64, spannedInfo.Architecture)
    Assert.False(spannedInfo.IsAppBundle)
    Assert.False(spannedInfo.IsSandboxed)
    Assert.False(spannedInfo.HasSeparateSpaces)
    Assert.Equal(DisplayServerKind.Headless, spannedInfo.DisplayServer)

    let spannedCaps = MacEnvironmentDetector.toPlatformCapabilities spannedInfo
    Assert.Equal(OsKind.MacOS, spannedCaps.Os)
    Assert.Equal(DisplayServerKind.Headless, spannedCaps.DisplayServer)
    Assert.True(spannedCaps.SupportsProgrammaticGlobalHotkeys)
    Assert.True(spannedCaps.SupportsVirtualDesktopOverlay)
    Assert.True(spannedCaps.SupportsSystemTray)
    Assert.False(spannedCaps.RequiresExternalShortcutSetupHint)

[<Fact>]
let ``detect reads valid macOS environment snapshot from host`` () =
    let info = MacEnvironmentDetector.detect ()
    let caps = MacEnvironmentDetector.toPlatformCapabilities info

    Assert.True(info.MacOsVersion.Major >= 12)
    Assert.Equal(RuntimeInformation.OSArchitecture, info.Architecture)
    Assert.Equal(OsKind.MacOS, caps.Os)
    Assert.Equal(not info.HasSeparateSpaces, caps.SupportsVirtualDesktopOverlay)
    Assert.True(caps.SupportsProgrammaticGlobalHotkeys)
    Assert.True(caps.SupportsSystemTray)
