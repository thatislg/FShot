namespace FShot.Platform.Abstractions.Paths

/// Hợp đồng đường dẫn chuẩn theo hệ điều hành.
/// Xem tài liệu 01_03_SystemIntegrationContracts.md, mục 1.1.
type IPlatformPaths =
    /// Thư mục lưu config.json.
    abstract ConfigDir: string
    /// Đường dẫn config.json.
    abstract ConfigFile: string
    /// Thư mục cache tạm.
    abstract CacheDir: string
    /// Thư mục ghi FShot_Current.log.
    abstract LogDir: string
    /// Thư mục chứa IPC socket / lock.
    abstract RuntimeDir: string
    /// Thư mục lưu ảnh mặc định.
    abstract GetDefaultPicturesDir: unit -> string
    /// Các đường dẫn tìm flameshot.ini để migrate.
    abstract GetFlameshotIniCandidates: unit -> string list

/// Cách thức đóng gói / phân phối của bản đang chạy.
/// Xem tài liệu 01_03_SystemIntegrationContracts.md, mục 1.2.
type PackagingKind =
    | Unpackaged
    | WindowsMsix
    | LinuxFlatpak
    | LinuxAppImage
    | LinuxSystemPackage
    | MacAppBundle

/// Hợp đồng thông tin gói cài.
type IPackageInfo =
    abstract PackagingKind: PackagingKind
    /// true đối với WindowsMsix / LinuxFlatpak / Mac App Sandbox.
    abstract IsSandboxed: bool
    /// Phiên bản hiển thị dạng "1.0.0".
    abstract DisplayVersion: string
