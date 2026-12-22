namespace FShot.Platform.MacOS.Paths

open System
open System.IO
open System.Runtime.InteropServices
open FShot.Platform.Abstractions.Paths

module private NativeLibSystem =
    [<DllImport("/usr/lib/libSystem.B.dylib", CallingConvention = CallingConvention.Cdecl)>]
    extern uint32 geteuid()

/// Các hàm thuần phân giải đường dẫn chuẩn macOS (Apple File System Basics).
/// Xem tài liệu 01_03_PathsIpcStartupAndSystemServices.md, mục 1.1.
module MacPathResolution =

    let private ensureHome (home: string) : string =
        if String.IsNullOrWhiteSpace home then
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)
        else
            home

    let configDir (home: string) : string =
        Path.Combine(ensureHome home, "Library", "Application Support", "FShot")

    let configFile (home: string) : string =
        Path.Combine(configDir home, "config.json")

    let cacheDir (home: string) : string =
        Path.Combine(ensureHome home, "Library", "Caches", "FShot")

    let logDir (home: string) : string =
        Path.Combine(ensureHome home, "Library", "Logs", "FShot")

    /// Trả về `$TMPDIR/fshot` nếu `tmpDir` hợp lệ (đường dẫn tuyệt đối),
    /// ngược lại fallback về `/tmp/fshot-<uid>`.
    let runtimeDir (tmpDir: string option) (uid: uint32) : string =
        match tmpDir with
        | Some v when not (String.IsNullOrWhiteSpace v) && Path.IsPathFullyQualified(v) ->
            Path.Combine(v.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar), "fshot")
        | _ ->
            sprintf "/tmp/fshot-%d" uid

    let defaultPicturesDir (home: string) (specialFolderPictures: string option) : string =
        match specialFolderPictures with
        | Some p when not (String.IsNullOrWhiteSpace p) && Path.IsPathFullyQualified(p) -> p
        | _ -> Path.Combine(ensureHome home, "Pictures")

    let flameshotIniCandidates (home: string) : string list =
        [ Path.Combine(ensureHome home, ".config", "flameshot", "flameshot.ini") ]

/// Triển khai `IPlatformPaths` chuẩn macOS.
/// Xem tài liệu 01_03_PathsIpcStartupAndSystemServices.md, mục 1.1.
type MacPlatformPaths() =

    let resolveHome () =
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)

    let resolveTmpDir () =
        match Environment.GetEnvironmentVariable("TMPDIR") with
        | v when not (String.IsNullOrWhiteSpace v) -> Some v
        | _ -> None

    let resolveUid () =
        try
            NativeLibSystem.geteuid()
        with _ ->
            0u

    interface IPlatformPaths with
        member _.ConfigDir = MacPathResolution.configDir (resolveHome ())
        member _.ConfigFile = MacPathResolution.configFile (resolveHome ())
        member _.CacheDir = MacPathResolution.cacheDir (resolveHome ())
        member _.LogDir = MacPathResolution.logDir (resolveHome ())
        member _.RuntimeDir = MacPathResolution.runtimeDir (resolveTmpDir ()) (resolveUid ())

        member _.GetDefaultPicturesDir() =
            let myPictures = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures)
            let picturesOpt =
                if String.IsNullOrWhiteSpace myPictures then None else Some myPictures
            MacPathResolution.defaultPicturesDir (resolveHome ()) picturesOpt

        member _.GetFlameshotIniCandidates() =
            MacPathResolution.flameshotIniCandidates (resolveHome ())
