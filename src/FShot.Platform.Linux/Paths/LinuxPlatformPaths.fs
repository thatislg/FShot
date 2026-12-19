namespace FShot.Platform.Linux.Paths

open System
open System.IO
open System.Runtime.InteropServices
open FShot.Platform.Abstractions.Paths

module private NativeLibc =
    [<DllImport("libc.so.6")>]
    extern uint32 geteuid()

/// Các hàm thuần (nhận home/env) để dễ unit test.
module LinuxPathResolution =

    let home () = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)

    /// Chỉ chấp nhận biến XDG khi không rỗng và là đường dẫn tuyệt đối; ngược lại fallback.
    let xdgOrDefault (envVar: string) (fallback: string) : string =
        match Environment.GetEnvironmentVariable(envVar) with
        | v when not (String.IsNullOrWhiteSpace v) && Path.IsPathFullyQualified(v) -> v
        | _ -> fallback

    let configHome () = xdgOrDefault "XDG_CONFIG_HOME" (Path.Combine(home (), ".config"))
    let cacheHome () = xdgOrDefault "XDG_CACHE_HOME" (Path.Combine(home (), ".cache"))
    let stateHome () = xdgOrDefault "XDG_STATE_HOME" (Path.Combine(home (), ".local", "state"))

    /// Fallback RuntimeDir `/tmp/fshot-<uid>` với quyền `0700` (chống chiếm quyền IPC socket).
    let runtimeDirFallback () : string =
        let uid = NativeLibc.geteuid()
        let dir = Path.Combine(Path.GetTempPath(), sprintf "fshot-%d" uid)
        Directory.CreateDirectory(
            dir,
            UnixFileMode.UserRead ||| UnixFileMode.UserWrite ||| UnixFileMode.UserExecute)
        |> ignore
        dir

    let runtimeDir () : string =
        match Environment.GetEnvironmentVariable("XDG_RUNTIME_DIR") with
        | v when not (String.IsNullOrWhiteSpace v) && Path.IsPathFullyQualified(v) ->
            Path.Combine(v, "fshot")
        | _ -> runtimeDirFallback ()

    /// Parse dòng `XDG_PICTURES_DIR="..."` trong user-dirs.dirs, thay `$HOME` bằng thư mục nhà.
    let parsePicturesDirFromUserDirs (configHome: string) (home: string) : string option =
        let file = Path.Combine(configHome, "user-dirs.dirs")
        if not (File.Exists file) then
            None
        else
            try
                File.ReadAllLines(file)
                |> Array.tryPick (fun line ->
                    let t = line.Trim()
                    if t.StartsWith("XDG_PICTURES_DIR=", StringComparison.Ordinal) then
                        let value = t.Substring("XDG_PICTURES_DIR=".Length).Trim().Trim('"')
                        Some(value.Replace("$HOME", home))
                    else
                        None)
            with _ ->
                None

    /// Thư mục ảnh mặc định: XDG_PICTURES_DIR → user-dirs.dirs → ~/Pictures (đa ngôn ngữ).
    let defaultPicturesDir () : string =
        let h = home ()
        match Environment.GetEnvironmentVariable("XDG_PICTURES_DIR") with
        | v when not (String.IsNullOrWhiteSpace v) && Path.IsPathFullyQualified(v) -> v
        | _ ->
            match parsePicturesDirFromUserDirs (configHome ()) h with
            | Some dir when Directory.Exists dir -> dir
            | _ ->
                let pictures = Path.Combine(h, "Pictures")
                if Directory.Exists pictures then pictures else h

    /// Các đường dẫn tìm flameshot.ini: native, Flatpak, Snap.
    let flameshotIniCandidates () : string list =
        let h = home ()
        let ch = configHome ()
        [
          Path.Combine(ch, "flameshot", "flameshot.ini")
          Path.Combine(h, ".var", "app", "org.flameshot.Flameshot", "config", "flameshot", "flameshot.ini")
          Path.Combine(h, "snap", "flameshot", "current", ".config", "flameshot", "flameshot.ini")
        ]

/// Triển khai IPlatformPaths chuẩn XDG Base Directory.
type LinuxPlatformPaths() =
    interface IPlatformPaths with
        member _.ConfigDir = Path.Combine(LinuxPathResolution.configHome (), "FShot")
        member _.ConfigFile = Path.Combine(LinuxPathResolution.configHome (), "FShot", "config.json")
        member _.CacheDir = Path.Combine(LinuxPathResolution.cacheHome (), "FShot")
        member _.LogDir = Path.Combine(LinuxPathResolution.stateHome (), "FShot", "logs")
        member _.RuntimeDir = LinuxPathResolution.runtimeDir ()
        member _.GetDefaultPicturesDir() = LinuxPathResolution.defaultPicturesDir ()
        member _.GetFlameshotIniCandidates() = LinuxPathResolution.flameshotIniCandidates ()
