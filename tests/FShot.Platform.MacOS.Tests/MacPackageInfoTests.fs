module FShot.Platform.MacOS.Tests.MacPackageInfoTests

open System
open System.IO
open Xunit
open FShot.Platform.Abstractions.Paths
open FShot.Platform.MacOS.Environment

let private createTempAppBundle (infoPlistContent: string option) : string * string =
    let root = Path.Combine(Path.GetTempPath(), "fshot-pkg-test-" + Guid.NewGuid().ToString("N"))
    let contentsDir = Path.Combine(root, "FShot.app", "Contents")
    let macOsDir = Path.Combine(contentsDir, "MacOS")
    Directory.CreateDirectory(macOsDir) |> ignore

    match infoPlistContent with
    | Some xml -> File.WriteAllText(Path.Combine(contentsDir, "Info.plist"), xml)
    | None -> ()

    (root, Path.Combine(macOsDir, "FShot"))

[<Fact>]
let ``MacPackageInfo detects simulated app bundle and reads CFBundleShortVersionString`` () =
    let plistXml =
        """<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0">
<dict>
    <key>CFBundleIdentifier</key>
    <string>org.fshot.FShot</string>
    <key>CFBundleShortVersionString</key>
    <string>2.4.1</string>
    <key>CFBundleVersion</key>
    <string>241</string>
</dict>
</plist>"""

    let (root, exePath) = createTempAppBundle (Some plistXml)
    try
        let pkg = MacPackageInfo(exePath, "container-id")
        let info = pkg :> IPackageInfo

        Assert.Equal(PackagingKind.MacAppBundle, info.PackagingKind)
        Assert.True(info.IsSandboxed)
        Assert.Equal("2.4.1", info.DisplayVersion)
        Assert.Equal(Some(Path.Combine(root, "FShot.app", "Contents", "Info.plist")), pkg.InfoPlistPath)
    finally
        if Directory.Exists(root) then
            Directory.Delete(root, true)

[<Fact>]
let ``MacPackageInfo falls back when app bundle has missing or invalid Info.plist`` () =
    let (root, exePath) = createTempAppBundle None
    try
        let resolved = MacPackageDetection.resolveDisplayVersion exePath (fun () -> "1.9.9")
        Assert.Equal("1.9.9", resolved)

        let pkg = MacPackageInfo(exePath, "")
        let info = pkg :> IPackageInfo
        Assert.Equal(PackagingKind.MacAppBundle, info.PackagingKind)
        Assert.False(info.IsSandboxed)
        Assert.False(String.IsNullOrWhiteSpace info.DisplayVersion)
    finally
        if Directory.Exists(root) then
            Directory.Delete(root, true)

[<Fact>]
let ``MacPackageInfo detects unpackaged executable and non-sandboxed state`` () =
    let pkg = MacPackageInfo("/usr/local/bin/fshot", "")
    let info = pkg :> IPackageInfo

    Assert.Equal(PackagingKind.Unpackaged, info.PackagingKind)
    Assert.False(info.IsSandboxed)
    Assert.Equal(None, pkg.InfoPlistPath)
    Assert.False(String.IsNullOrWhiteSpace info.DisplayVersion)

[<Fact>]
let ``tryParseBundleShortVersionFromXml handles malformed xml gracefully`` () =
    Assert.Equal(None, MacPackageDetection.tryParseBundleShortVersionFromXml "")
    Assert.Equal(None, MacPackageDetection.tryParseBundleShortVersionFromXml "<not-xml")
    Assert.Equal(None, MacPackageDetection.tryParseBundleShortVersionFromXml "<plist><dict><key>Other</key><string>1.0</string></dict></plist>")
