namespace FShot.Platform.Win32

open System
open System.IO
open FShot.Platform.Abstractions.Paths

/// Triển khai IPlatformPaths cho Windows (Win32).
type Win32PlatformPaths() =
    interface IPlatformPaths with
        member _.ConfigDir =
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "FShot")

        member _.ConfigFile =
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "FShot", "config.json")

        member _.CacheDir =
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FShot", "cache")

        member _.LogDir =
            Path.Combine(Path.GetTempPath(), "FShot", "logs")

        member _.RuntimeDir =
            Path.Combine(Path.GetTempPath(), "FShot")

        member _.GetDefaultPicturesDir() =
            Environment.GetFolderPath(Environment.SpecialFolder.MyPictures)

        member _.GetFlameshotIniCandidates() =
            [
              Path.Combine(
                  Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                  "flameshot",
                  "flameshot.ini")
            ]
