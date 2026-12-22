module FShot.Platform.MacOS.Tests.MacStartupServiceTests

open System
open System.IO
open System.Xml.Linq
open Xunit
open FShot.Platform.Abstractions.Paths
open FShot.Platform.Abstractions.Startup
open FShot.Platform.MacOS.Startup

type private FakePackageInfo(kind: PackagingKind) =
    interface IPackageInfo with
        member _.PackagingKind = kind
        member _.IsSandboxed = false
        member _.DisplayVersion = "1.0.0"

let private createTempLaunchAgentsDir () =
    let dir = Path.Combine(Path.GetTempPath(), "fshot-launchagent-" + Guid.NewGuid().ToString("N"))
    Directory.CreateDirectory(dir) |> ignore
    dir

[<Fact>]
let ``MacLaunchAgent buildPlistXml produces valid plist and escapes XML while preserving spaces`` () =
    let exePath = "/Users/dev/My Apps & Tools/FShot.app/Contents/MacOS/FShot"
    let xml = MacLaunchAgent.buildPlistXml exePath

    let doc = XDocument.Parse(xml)
    let dict = doc.Root.Element(XName.Get "dict")
    Assert.NotNull(dict)
    Assert.Contains("<string>org.fshot.FShot</string>", xml)
    Assert.Contains("My Apps &amp; Tools", xml)
    Assert.Contains("<string>daemon</string>", xml)
    Assert.Contains("<key>RunAtLoad</key>", xml)
    Assert.Contains("<key>LimitLoadToSessionType</key>", xml)
    Assert.Contains("<string>Aqua</string>", xml)

[<Fact>]
let ``MacStartupService LaunchAgent fallback creates, checks, and removes plist`` () =
    let dir = createTempLaunchAgentsDir ()
    try
        let exePath = "/Users/dev/My Apps/FShot"
        let svc =
            MacStartupService(
                FakePackageInfo(PackagingKind.Unpackaged),
                Version(14, 0, 0),
                dir,
                exePath,
                (fun () -> failwith "SMAppService should not be called"),
                (fun () -> failwith "SMAppService should not be called"),
                (fun () -> failwith "SMAppService should not be called")
            )

        let startup = svc :> IStartupService
        Assert.False(svc.UsesSmAppService)
        Assert.False(startup.IsEnabledAsync() |> Async.RunSynchronously)

        let enabledRes = startup.SetEnabledAsync(true) |> Async.RunSynchronously
        Assert.Equal(Ok true, enabledRes)
        Assert.True(File.Exists(svc.LaunchAgentPlistPath))
        Assert.True(startup.IsEnabledAsync() |> Async.RunSynchronously)

        let content = File.ReadAllText(svc.LaunchAgentPlistPath)
        Assert.Contains("/Users/dev/My Apps/FShot", content)

        let disabledRes = startup.SetEnabledAsync(false) |> Async.RunSynchronously
        Assert.Equal(Ok false, disabledRes)
        Assert.False(File.Exists(svc.LaunchAgentPlistPath))
        Assert.False(startup.IsEnabledAsync() |> Async.RunSynchronously)
    finally
        if Directory.Exists(dir) then
            Directory.Delete(dir, true)

[<Fact>]
let ``MacStartupService uses LaunchAgent fallback on MacAppBundle when macOS < 13`` () =
    let dir = createTempLaunchAgentsDir ()
    try
        let svc =
            MacStartupService(
                FakePackageInfo(PackagingKind.MacAppBundle),
                Version(12, 6, 0),
                dir,
                "/Applications/FShot.app/Contents/MacOS/FShot",
                (fun () -> failwith "SMAppService should not be called on macOS 12"),
                (fun () -> failwith "SMAppService should not be called on macOS 12"),
                (fun () -> failwith "SMAppService should not be called on macOS 12")
            )

        Assert.False(svc.UsesSmAppService)
    finally
        if Directory.Exists(dir) then
            Directory.Delete(dir, true)

[<Fact>]
let ``MacStartupService uses SMAppService on MacAppBundle macOS 13+ and maps requiresApproval`` () =
    let dir = createTempLaunchAgentsDir ()
    try
        let mutable statusCode = 0
        let mutable registerResult = 2
        let mutable unregisterResult = 0

        let svc =
            MacStartupService(
                FakePackageInfo(PackagingKind.MacAppBundle),
                Version(14, 5, 0),
                dir,
                "/Applications/FShot.app/Contents/MacOS/FShot",
                (fun () -> statusCode),
                (fun () -> registerResult),
                (fun () -> unregisterResult)
            )

        let startup = svc :> IStartupService
        Assert.True(svc.UsesSmAppService)
        Assert.False(startup.IsEnabledAsync() |> Async.RunSynchronously)

        Assert.Equal(Error StartupError.DisabledByUserInSystemSettings, startup.SetEnabledAsync(true) |> Async.RunSynchronously)

        registerResult <- 0
        statusCode <- 1
        Assert.Equal(Ok true, startup.SetEnabledAsync(true) |> Async.RunSynchronously)
        Assert.True(startup.IsEnabledAsync() |> Async.RunSynchronously)

        unregisterResult <- 0
        statusCode <- 0
        Assert.Equal(Ok false, startup.SetEnabledAsync(false) |> Async.RunSynchronously)
    finally
        if Directory.Exists(dir) then
            Directory.Delete(dir, true)
