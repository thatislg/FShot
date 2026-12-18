namespace FShot.Platform.Win32

open FShot.Platform.Abstractions.Paths
open FShot.Platform.Win32.Startup

/// Triển khai IPackageInfo cho Windows (MSIX / portable).
type Win32PackageInfo() =
    interface IPackageInfo with
        member _.PackagingKind =
            if PackageInfo.isPackaged then PackagingKind.WindowsMsix else PackagingKind.Unpackaged

        member _.IsSandboxed = PackageInfo.isPackaged

        member _.DisplayVersion = PackageInfo.displayVersion()
