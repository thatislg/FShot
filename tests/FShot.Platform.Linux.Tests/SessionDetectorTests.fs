module FShot.Platform.Linux.Tests.SessionDetectorTests

open System
open FShot.Platform.Abstractions.Paths
open FShot.Platform.Abstractions.Platform
open FShot.Platform.Linux.Environment
open Xunit

/// Thiết lập biến môi trường tạm thời, tự khôi phục sau khi chạy (try/finally).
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

let private sessionVars wayland sessionType display =
    [ "WAYLAND_DISPLAY", wayland; "XDG_SESSION_TYPE", sessionType; "DISPLAY", display ]

// ---------- Display Server ----------

[<Fact>]
let ``Wayland được nhận diện khi WAYLAND_DISPLAY không rỗng`` () =
    withEnv (sessionVars (Some "wayland-0") None (Some ":0")) (fun () ->
        Assert.Equal(DisplayServerKind.Wayland, LinuxSessionDetector.detectDisplayServer()))

[<Fact>]
let ``Wayland được nhận diện qua XDG_SESSION_TYPE=wayland`` () =
    withEnv (sessionVars None (Some "wayland") (Some ":0")) (fun () ->
        Assert.Equal(DisplayServerKind.Wayland, LinuxSessionDetector.detectDisplayServer()))

[<Fact>]
let ``X11 được nhận diện khi chỉ có DISPLAY`` () =
    withEnv (sessionVars None (Some "x11") (Some ":0")) (fun () ->
        Assert.Equal(DisplayServerKind.X11, LinuxSessionDetector.detectDisplayServer()))

[<Fact>]
let ``Headless được nhận diện khi không có display`` () =
    withEnv (sessionVars None None None) (fun () ->
        Assert.Equal(DisplayServerKind.Headless, LinuxSessionDetector.detectDisplayServer()))

[<Fact>]
let ``Chống bẫy XWayland - Wayland thắng DISPLAY`` () =
    withEnv (sessionVars (Some "wayland-1") (Some "wayland") (Some ":0")) (fun () ->
        Assert.Equal(DisplayServerKind.Wayland, LinuxSessionDetector.detectDisplayServer()))

// ---------- Desktop Environment ----------

let private desktopVars xdgCurrent desktopSession =
    [ "XDG_CURRENT_DESKTOP", xdgCurrent; "DESKTOP_SESSION", desktopSession ]

[<Fact>]
let ``GNOME được nhận diện`` () =
    withEnv (desktopVars (Some "GNOME") None) (fun () ->
        Assert.Equal(DesktopEnvironmentKind.Gnome, LinuxSessionDetector.detectDesktopEnvironment()))

[<Fact>]
let ``Ubuntu GNOME được nhận diện`` () =
    withEnv (desktopVars (Some "ubuntu:GNOME") None) (fun () ->
        Assert.Equal(DesktopEnvironmentKind.Gnome, LinuxSessionDetector.detectDesktopEnvironment()))

[<Fact>]
let ``KDE được nhận diện`` () =
    withEnv (desktopVars (Some "KDE") None) (fun () ->
        Assert.Equal(DesktopEnvironmentKind.KdePlasma, LinuxSessionDetector.detectDesktopEnvironment()))

[<Fact>]
let ``Hyprland (Wlroots) được nhận diện`` () =
    withEnv (desktopVars (Some "Hyprland") None) (fun () ->
        Assert.Equal(DesktopEnvironmentKind.Wlroots, LinuxSessionDetector.detectDesktopEnvironment()))

[<Fact>]
let ``COSMIC được nhận diện`` () =
    withEnv (desktopVars (Some "COSMIC") None) (fun () ->
        Assert.Equal(DesktopEnvironmentKind.Cosmic, LinuxSessionDetector.detectDesktopEnvironment()))

[<Fact>]
let ``XFCE (TraditionalX11) được nhận diện`` () =
    withEnv (desktopVars (Some "XFCE") None) (fun () ->
        Assert.Equal(DesktopEnvironmentKind.TraditionalX11, LinuxSessionDetector.detectDesktopEnvironment()))

[<Fact>]
let ``Unknown khi không có gợi ý DE`` () =
    withEnv (desktopVars None None) (fun () ->
        Assert.Equal(DesktopEnvironmentKind.Unknown, LinuxSessionDetector.detectDesktopEnvironment()))

// ---------- Packaging ----------

let private packagingVars flatpakId appImage appDir =
    [ "FLATPAK_ID", flatpakId; "APPIMAGE", appImage; "APPDIR", appDir ]

[<Fact>]
let ``Flatpak được nhận diện qua FLATPAK_ID`` () =
    withEnv (packagingVars (Some "org.fshot.FShot") None None) (fun () ->
        Assert.Equal(PackagingKind.LinuxFlatpak, LinuxPackageDetection.detectPackagingKind()))

[<Fact>]
let ``AppImage được nhận diện qua APPIMAGE và APPDIR`` () =
    withEnv (packagingVars None (Some "/home/u/FShot.AppImage") (Some "/tmp/.mount_FShotXXXX")) (fun () ->
        Assert.Equal(PackagingKind.LinuxAppImage, LinuxPackageDetection.detectPackagingKind()))

[<Fact>]
let ``Unpackaged mặc định khi không có gợi ý`` () =
    withEnv (packagingVars None None None) (fun () ->
        Assert.Equal(PackagingKind.Unpackaged, LinuxPackageDetection.detectPackagingKind()))
