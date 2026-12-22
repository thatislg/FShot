module FShot.Platform.MacOS.Tests.MacFileExplorerServiceTests

open System
open System.IO
open Xunit
open FShot.Platform.Abstractions.FileExplorer
open FShot.Platform.MacOS.FileSystem

[<Theory>]
[<InlineData("https://example.com/path?a=1", true)>]
[<InlineData("http://localhost:8080/", true)>]
[<InlineData("x-apple.systempreferences:com.apple.preference.security?Privacy_ScreenCapture", true)>]
[<InlineData("X-APPLE.SYSTEMPREFERENCES:com.apple.preference.security?Privacy_Accessibility", true)>]
[<InlineData("file:///etc/passwd", false)>]
[<InlineData("javascript:alert(1)", false)>]
[<InlineData("ftp://example.com", false)>]
[<InlineData("https://", false)>]
[<InlineData("not-a-url", false)>]
[<InlineData("", false)>]
let ``isAllowedUrl validates supported URL schemes`` (url: string, expected: bool) =
    Assert.Equal(expected, MacOpenCommand.isAllowedUrl url)

[<Fact>]
let ``MacFileExplorerService returns false without invoking open for missing paths or disallowed URLs`` () =
    let mutable called = false
    let svc = MacFileExplorerService(fun _ -> called <- true; true) :> IFileExplorerService

    let missingDir = Path.Combine(Path.GetTempPath(), "fshot-missing-dir-" + Guid.NewGuid().ToString("N"))
    let missingFile = Path.Combine(missingDir, "shot.png")

    Assert.False(svc.OpenFolder(null))
    Assert.False(svc.OpenFolder(""))
    Assert.False(svc.OpenFolder(missingDir))
    Assert.False(svc.RevealFile(null))
    Assert.False(svc.RevealFile(""))
    Assert.False(svc.RevealFile(missingFile))
    Assert.False(svc.OpenUrl("file:///tmp/a.png"))
    Assert.False(svc.OpenUrl("javascript:void(0)"))
    Assert.False(called)

[<Fact>]
let ``MacFileExplorerService passes exact ArgumentList entries for folder, reveal -R, and URL`` () =
    let mutable lastArgs: string list = []
    let svc = MacFileExplorerService(fun args -> lastArgs <- args; true) :> IFileExplorerService

    let tempDir = Path.Combine(Path.GetTempPath(), "fshot explorer test " + Guid.NewGuid().ToString("N"))
    let tempFile = Path.Combine(tempDir, "ảnh chụp 日本語.png")
    Directory.CreateDirectory(tempDir) |> ignore
    File.WriteAllBytes(tempFile, [| 1uy; 2uy |])

    try
        Assert.True(svc.OpenFolder(tempDir))
        Assert.Equal<string list>([ tempDir ], lastArgs)

        Assert.True(svc.RevealFile(tempFile))
        Assert.Equal<string list>([ "-R"; tempFile ], lastArgs)

        let prefsUrl = "x-apple.systempreferences:com.apple.preference.security?Privacy_ScreenCapture"
        Assert.True(svc.OpenUrl(prefsUrl))
        Assert.Equal<string list>([ prefsUrl ], lastArgs)
    finally
        if Directory.Exists(tempDir) then
            Directory.Delete(tempDir, true)
