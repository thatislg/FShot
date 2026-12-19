namespace FShot.Platform.Linux.Environment

open System
open FShot.Platform.Abstractions.Platform

/// Desktop Environment đang chạy (dùng để đưa hướng dẫn phím tắt / quyết định fallback capture).
type DesktopEnvironmentKind =
    | Gnome
    | KdePlasma
    | Wlroots
    | Cosmic
    | TraditionalX11
    | Unknown

/// Bản chụp bất biến môi trường Linux (display server + DE).
type LinuxEnvironmentInfo =
    {
      DisplayServer: DisplayServerKind
      DesktopEnvironment: DesktopEnvironmentKind
    }

/// Bộ nhận diện môi trường Linux.
/// Xem tài liệu 04_01_OverviewAndSessionDetection.md.
module LinuxSessionDetector =

    let private env (name: string) = Environment.GetEnvironmentVariable(name)

    let private isNonEmpty (s: string) = not (String.IsNullOrWhiteSpace s)

    /// Xác định display server. Ưu tiên Wayland TRƯỚC X11 để chống bẫy XWayland
    /// (trên phiên Wayland hiện đại `DISPLAY=:0` vẫn tồn tại cho XWayland; nếu kiểm tra
    /// ngược sẽ nhận nhầm Wayland thành X11 và gọi XGetImage chỉ chụp được màn hình đen).
    let detectDisplayServer () : DisplayServerKind =
        let waylandDisplay = env "WAYLAND_DISPLAY"
        let xdgSessionType = env "XDG_SESSION_TYPE"
        let display = env "DISPLAY"

        if isNonEmpty waylandDisplay
           || (isNonEmpty xdgSessionType && xdgSessionType.Trim().Equals("wayland", StringComparison.OrdinalIgnoreCase)) then
            DisplayServerKind.Wayland
        elif isNonEmpty display then
            DisplayServerKind.X11
        else
            DisplayServerKind.Headless

    /// Phân loại Desktop Environment từ XDG_CURRENT_DESKTOP / DESKTOP_SESSION
    /// (có thể là danh sách phân tách bằng `:` ví dụ "ubuntu:GNOME").
    let detectDesktopEnvironment () : DesktopEnvironmentKind =
        let xdgCurrent = env "XDG_CURRENT_DESKTOP"
        let desktopSession = env "DESKTOP_SESSION"

        let combined =
            [ xdgCurrent; desktopSession ]
            |> List.choose (fun s -> if isNull s then None else Some s)
            |> String.concat ":"
            |> fun s -> s.ToLowerInvariant()

        let contains (token: string) = combined.Contains(token)

        if contains "gnome" || contains "ubuntu" || contains "budgie" || contains "pantheon" || contains "unity" then
            Gnome
        elif contains "kde" || contains "plasma" then
            KdePlasma
        elif contains "hyprland" || contains "sway" || contains "river" || contains "wayfire" then
            Wlroots
        elif contains "cosmic" then
            Cosmic
        elif contains "xfce" || contains "cinnamon" || contains "mate" || contains "lxqt"
             || contains "lxde" || contains "i3" || contains "bspwm" || contains "openbox" then
            TraditionalX11
        else
            Unknown

    /// Bản chụp môi trường bất biến.
    let detect () : LinuxEnvironmentInfo =
        {
          DisplayServer = detectDisplayServer ()
          DesktopEnvironment = detectDesktopEnvironment ()
        }
