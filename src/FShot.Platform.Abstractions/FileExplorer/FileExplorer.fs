namespace FShot.Platform.Abstractions.FileExplorer

/// Hợp đồng mở trình quản lý file / trình duyệt mặc định (đa nền tảng).
/// Thay thế triệt để mọi lời gọi `explorer.exe`.
/// Xem tài liệu 01_03_SystemIntegrationContracts.md, mục 4.
type IFileExplorerService =
    /// Mở thư mục trong File Explorer / Nautilus / Dolphin / Finder.
    abstract OpenFolder: folderPath: string -> bool
    /// Mở thư mục chứa file và chọn sẵn (highlight) file đó.
    abstract RevealFile: filePath: string -> bool
    /// Mở liên kết web trên trình duyệt mặc định.
    abstract OpenUrl: url: string -> bool
