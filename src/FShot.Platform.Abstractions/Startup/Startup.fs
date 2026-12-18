namespace FShot.Platform.Abstractions.Startup

/// Lỗi khi đăng ký / hủy đăng ký tự khởi động cùng hệ thống.
/// Xem tài liệu 01_03_SystemIntegrationContracts.md, mục 3.
type StartupError =
    | AccessDenied
    | DisabledByUserInSystemSettings
    | IoError of detail: string
    | Unsupported of detail: string

/// Hợp đồng tự khởi động cùng hệ thống.
type IStartupService =
    /// Trạng thái khởi động hiện tại.
    abstract IsEnabledAsync: unit -> Async<bool>
    /// Bật / tắt khởi động; trả về trạng thái thực tế sau khi áp dụng.
    abstract SetEnabledAsync: enabled: bool -> Async<Result<bool, StartupError>>
