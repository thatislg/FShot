module FShot.Platform.MacOS.Tests.MacPlatformPathsTests

open System
open System.IO
open Xunit
open FShot.Platform.Abstractions.Paths
open FShot.Platform.MacOS.Paths

[<Fact>]
let ``MacPathResolution maps standard macOS Library and Pictures directories`` () =
    let home = "/Users/alice"

    Assert.Equal("/Users/alice/Library/Application Support/FShot", MacPathResolution.configDir home)
    Assert.Equal("/Users/alice/Library/Application Support/FShot/config.json", MacPathResolution.configFile home)
    Assert.Equal("/Users/alice/Library/Caches/FShot", MacPathResolution.cacheDir home)
    Assert.Equal("/Users/alice/Library/Logs/FShot", MacPathResolution.logDir home)
    Assert.Equal("/Users/alice/Pictures", MacPathResolution.defaultPicturesDir home None)
    Assert.Equal("/Users/alice/Pictures/Custom", MacPathResolution.defaultPicturesDir home (Some "/Users/alice/Pictures/Custom"))
    Assert.Equal<string list>(
        [ "/Users/alice/.config/flameshot/flameshot.ini" ],
        MacPathResolution.flameshotIniCandidates home
    )

[<Fact>]
let ``MacPathResolution runtimeDir uses TMPDIR when absolute and falls back to /tmp/fshot-uid`` () =
    Assert.Equal(
        "/var/folders/ab/cd/T/fshot",
        MacPathResolution.runtimeDir (Some "/var/folders/ab/cd/T/") 501u
    )
    Assert.Equal(
        "/tmp/fshot-501",
        MacPathResolution.runtimeDir None 501u
    )
    Assert.Equal(
        "/tmp/fshot-501",
        MacPathResolution.runtimeDir (Some "relative/tmp") 501u
    )
    Assert.Equal(
        "/tmp/fshot-501",
        MacPathResolution.runtimeDir (Some "   ") 501u
    )

[<Fact>]
let ``MacPlatformPaths returns non-empty fully-qualified paths independent of cwd`` () =
    let paths = MacPlatformPaths() :> IPlatformPaths
    let originalCwd = Directory.GetCurrentDirectory()
    let tempCwd = Path.Combine(Path.GetTempPath(), "fshot-paths-cwd-" + Guid.NewGuid().ToString("N"))

    Directory.CreateDirectory(tempCwd) |> ignore
    try
        let before =
            (paths.ConfigDir, paths.ConfigFile, paths.CacheDir, paths.LogDir, paths.RuntimeDir, paths.GetDefaultPicturesDir(), paths.GetFlameshotIniCandidates())

        Directory.SetCurrentDirectory(tempCwd)

        let after =
            (paths.ConfigDir, paths.ConfigFile, paths.CacheDir, paths.LogDir, paths.RuntimeDir, paths.GetDefaultPicturesDir(), paths.GetFlameshotIniCandidates())

        Assert.Equal(before, after)

        let (configDir, configFile, cacheDir, logDir, runtimeDir, picturesDir, flameshotCandidates) = after
        for p in [ configDir; configFile; cacheDir; logDir; runtimeDir; picturesDir ] do
            Assert.False(String.IsNullOrWhiteSpace p)
            Assert.True(Path.IsPathFullyQualified p, $"Expected fully qualified path: {p}")

        Assert.NotEmpty(flameshotCandidates)
        for p in flameshotCandidates do
            Assert.True(Path.IsPathFullyQualified p, $"Expected fully qualified path: {p}")
    finally
        Directory.SetCurrentDirectory(originalCwd)
        if Directory.Exists(tempCwd) then
            Directory.Delete(tempCwd, true)
