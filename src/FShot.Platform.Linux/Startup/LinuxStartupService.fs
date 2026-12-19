namespace FShot.Platform.Linux.Startup

open System
open System.IO
open FShot.Platform.Abstractions.Paths
open FShot.Platform.Abstractions.Startup
open FShot.Platform.Linux.Paths

/// Tự khởi động cùng hệ thống trên Linux.
/// - Native / Portable / AppImage: ghi file XDG Autostart `~/.config/autostart/<AppId>.desktop`.
/// - Flatpak: gọi D-Bus `org.freedesktop.portal.Background.RequestBackground` (xem PL2.05+ khi có hạ tầng D-Bus).
type LinuxStartupService(paths: IPlatformPaths, packageInfo: IPackageInfo) =

    let appId = "org.fshot.FShot"

    // $APPIMAGE là hằng số theo vòng đời process (do AppImage runtime đặt trước khi chạy),
    // nên đọc EAGER lúc khởi tạo thay vì lazy trong async (tránh mất giá trị trên thread pool).
    let appImagePath =
        let p = Environment.GetEnvironmentVariable("APPIMAGE")
        if String.IsNullOrWhiteSpace p then None else Some p

    let autostartFile () =
        Path.Combine(LinuxPathResolution.configHome (), "autostart", appId + ".desktop")

    /// Đường dẫn lệnh `Exec=` chính xác. AppImage bắt buộc dùng `$APPIMAGE` (không dùng ProcessPath
    /// vì trỏ tới mount FUSE tạm `/tmp/.mount_FShotXXXX/...` sẽ biến mất sau khi đóng app).
    let buildExec () : string =
        match packageInfo.PackagingKind with
        | PackagingKind.LinuxAppImage ->
            match appImagePath with
            | Some p -> sprintf "\"%s\" daemon" p
            | None -> ""
        | _ ->
            let exe = Environment.ProcessPath
            if String.IsNullOrWhiteSpace exe then ""
            else sprintf "\"%s\" daemon" exe

    let buildDesktopContent () : string =
        [
          "[Desktop Entry]"
          "Type=Application"
          "Name=F-Shot"
          sprintf "Exec=%s" (buildExec ())
          sprintf "Icon=%s" appId
          "Terminal=false"
          "X-GNOME-Autostart-enabled=true"
          "StartupNotify=false"
          ""
        ]
        |> String.concat "\n"

    let writeAtomic (filePath: string) (content: string) =
        let dir = Path.GetDirectoryName(filePath)
        if not (String.IsNullOrEmpty dir) && not (Directory.Exists dir) then
            Directory.CreateDirectory(dir) |> ignore
        let tmp = filePath + ".tmp"
        File.WriteAllText(tmp, content)
        File.Move(tmp, filePath, true)

    interface IStartupService with
        member _.IsEnabledAsync() =
            async {
                match packageInfo.PackagingKind with
                | PackagingKind.LinuxFlatpak ->
                    // TODO: D-Bus Background portal (PL2.05+ khi có Tmds.DBus.Protocol).
                    return false
                | _ ->
                    let file = autostartFile ()
                    if not (File.Exists file) then
                        return false
                    else
                        let content = File.ReadAllText(file)
                        let disabled =
                            content.Contains("Hidden=true", StringComparison.Ordinal)
                            || content.Contains("X-GNOME-Autostart-enabled=false", StringComparison.Ordinal)
                        return not disabled
            }

        member _.SetEnabledAsync(enabled) =
            async {
                match packageInfo.PackagingKind with
                | PackagingKind.LinuxFlatpak ->
                    // TODO: gọi org.freedesktop.portal.Background.RequestBackground.
                    return Error(StartupError.Unsupported "Flatpak Background portal chưa được triển khai")
                | _ ->
                    let file = autostartFile ()
                    try
                        if enabled then
                            writeAtomic file (buildDesktopContent ())
                            return Ok true
                        else
                            if File.Exists file then File.Delete file
                            return Ok false
                    with ex ->
                        return Error(StartupError.IoError ex.Message)
            }
