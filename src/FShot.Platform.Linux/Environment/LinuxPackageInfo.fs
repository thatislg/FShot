namespace FShot.Platform.Linux.Environment

open System
open System.IO
open FShot.Platform.Abstractions.Paths

/// Nhận biết F-Shot đang chạy dưới dạng đóng gói nào trên Linux
/// (Flatpak / AppImage / system package / portable). Xem 04_01_OverviewAndSessionDetection.md, mục 2.3.
module LinuxPackageDetection =

    let private env (name: string) = Environment.GetEnvironmentVariable(name)

    /// Đường dẫn thực thi hiện tại (ưu tiên MainModule.FileName, fallback entry assembly).
    let private executablePath () =
        try
            let p = System.Diagnostics.Process.GetCurrentProcess().MainModule.FileName
            if File.Exists p then p
            else
                let asm = System.Reflection.Assembly.GetEntryAssembly()
                if isNull asm then "" else asm.Location
        with _ ->
            ""

    /// Xác định PackagingKind dựa trên biến môi trường + filesystem.
    let detectPackagingKind () : PackagingKind =
        let flatpakId = env "FLATPAK_ID"
        let appImage = env "APPIMAGE"
        let appDir = env "APPDIR"

        if File.Exists("/.flatpak-info") || not (String.IsNullOrWhiteSpace flatpakId) then
            PackagingKind.LinuxFlatpak
        elif not (String.IsNullOrWhiteSpace appImage) && not (String.IsNullOrWhiteSpace appDir) then
            PackagingKind.LinuxAppImage
        else
            let exe = executablePath ()
            if exe.StartsWith("/usr/bin/", StringComparison.Ordinal)
               || exe.StartsWith("/usr/lib/", StringComparison.Ordinal)
               || exe.StartsWith("/opt/", StringComparison.Ordinal) then
                PackagingKind.LinuxSystemPackage
            else
                PackagingKind.Unpackaged

    /// Phiên bản hiển thị "x.y.z" từ entry assembly.
    let displayVersion () : string =
        try
            let asm = System.Reflection.Assembly.GetEntryAssembly()
            if isNull asm then "?"
            else
                let v = asm.GetName().Version
                if isNull v then "?" else sprintf "%d.%d.%d" v.Major v.Minor v.Build
        with _ ->
            "?"

/// Triển khai IPackageInfo cho Linux.
type LinuxPackageInfo() =
    let packagingKind = LinuxPackageDetection.detectPackagingKind()
    let appImagePath =
        let p = System.Environment.GetEnvironmentVariable("APPIMAGE")
        if String.IsNullOrWhiteSpace p then None else Some p

    interface IPackageInfo with
        member _.PackagingKind = packagingKind
        member _.IsSandboxed = (packagingKind = PackagingKind.LinuxFlatpak)
        member _.DisplayVersion = LinuxPackageDetection.displayVersion()

    /// Đường dẫn `$APPIMAGE` thực (ngoài FUSE mount), dùng cho autostart. None nếu không phải AppImage.
    member _.AppImagePath = appImagePath
