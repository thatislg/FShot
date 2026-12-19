module FShot.Platform.Linux.Tests.LinuxStartupTests

open System
open System.IO
open FShot.Platform.Abstractions.Paths
open FShot.Platform.Abstractions.Startup
open FShot.Platform.Linux.Paths
open FShot.Platform.Linux.Startup
open Xunit

let private withEnv (mutations: (string * string option) list) (action: unit -> 'T) : 'T =
    let saved = mutations |> List.map (fun (k, _) -> k, Environment.GetEnvironmentVariable(k))
    try
        for (k, v) in mutations do
            match v with
            | Some value -> Environment.SetEnvironmentVariable(k, value)
            | None -> Environment.SetEnvironmentVariable(k, null)
        action ()
    finally
        for (k, v) in saved do
            Environment.SetEnvironmentVariable(k, v)

type private FakePackageInfo(kind: PackagingKind) =
    interface IPackageInfo with
        member _.PackagingKind = kind
        member _.IsSandboxed = (kind = PackagingKind.LinuxFlatpak)
        member _.DisplayVersion = "1.0.0"

let private newConfigHome () =
    let dir = Path.Combine(Path.GetTempPath(), "fshot_test_" + Guid.NewGuid().ToString("N"))
    Directory.CreateDirectory(dir) |> ignore
    dir

let private cleanup (dir: string) =
    try
        if Directory.Exists dir then Directory.Delete(dir, true)
    with _ -> ()

let private autostartPath (configHome: string) =
    Path.Combine(configHome, "autostart", "org.fshot.FShot.desktop")

[<Fact>]
let ``SetEnabled true tạo file autostart .desktop`` () =
    let configHome = newConfigHome ()
    try
        withEnv [ "XDG_CONFIG_HOME", Some configHome ] (fun () ->
            let service = new LinuxStartupService(LinuxPlatformPaths(), FakePackageInfo(PackagingKind.Unpackaged))
            let result = (service :> IStartupService).SetEnabledAsync(true) |> Async.RunSynchronously
            match result with
            | Ok true -> ()
            | _ -> Assert.Fail("Expected Ok true")

            let file = autostartPath configHome
            Assert.True(File.Exists file)
            let content = File.ReadAllText(file)
            Assert.Contains("Exec=", content)
            Assert.Contains("daemon", content)
            Assert.Contains("X-GNOME-Autostart-enabled=true", content))
    finally
        cleanup configHome

[<Fact>]
let ``SetEnabled false xóa file autostart`` () =
    let configHome = newConfigHome ()
    try
        withEnv [ "XDG_CONFIG_HOME", Some configHome ] (fun () ->
            let service = new LinuxStartupService(LinuxPlatformPaths(), FakePackageInfo(PackagingKind.Unpackaged))
            (service :> IStartupService).SetEnabledAsync(true) |> Async.RunSynchronously |> ignore
            Assert.True(File.Exists(autostartPath configHome))

            let result = (service :> IStartupService).SetEnabledAsync(false) |> Async.RunSynchronously
            match result with
            | Ok false -> ()
            | _ -> Assert.Fail("Expected Ok false")
            Assert.False(File.Exists(autostartPath configHome)))
    finally
        cleanup configHome

[<Fact>]
let ``AppImage dùng $APPIMAGE và escape khoảng trắng`` () =
    let configHome = newConfigHome ()
    try
        withEnv [ "XDG_CONFIG_HOME", Some configHome; "APPIMAGE", Some "/home/user/My FShot.AppImage" ] (fun () ->
            let service = new LinuxStartupService(LinuxPlatformPaths(), FakePackageInfo(PackagingKind.LinuxAppImage))
            (service :> IStartupService).SetEnabledAsync(true) |> Async.RunSynchronously |> ignore

            let content = File.ReadAllText(autostartPath configHome)
            Assert.Contains("\"/home/user/My FShot.AppImage\" daemon", content))
    finally
        cleanup configHome

[<Fact>]
let ``IsEnabled false khi file chứa Hidden=true`` () =
    let configHome = newConfigHome ()
    try
        withEnv [ "XDG_CONFIG_HOME", Some configHome ] (fun () ->
            let dir = Path.Combine(configHome, "autostart")
            Directory.CreateDirectory(dir) |> ignore
            File.WriteAllText(autostartPath configHome, "[Desktop Entry]\nHidden=true\n")

            let service = new LinuxStartupService(LinuxPlatformPaths(), FakePackageInfo(PackagingKind.Unpackaged))
            let enabled = (service :> IStartupService).IsEnabledAsync() |> Async.RunSynchronously
            Assert.False(enabled))
    finally
        cleanup configHome

[<Fact>]
let ``IsEnabled true khi file autostart hợp lệ`` () =
    let configHome = newConfigHome ()
    try
        withEnv [ "XDG_CONFIG_HOME", Some configHome ] (fun () ->
            let service = new LinuxStartupService(LinuxPlatformPaths(), FakePackageInfo(PackagingKind.Unpackaged))
            (service :> IStartupService).SetEnabledAsync(true) |> Async.RunSynchronously |> ignore
            let enabled = (service :> IStartupService).IsEnabledAsync() |> Async.RunSynchronously
            Assert.True(enabled))
    finally
        cleanup configHome
