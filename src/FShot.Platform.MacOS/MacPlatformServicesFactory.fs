namespace FShot.Platform.MacOS

open FShot.Platform.Abstractions.Notifications
open FShot.Platform.Abstractions.Platform

/// Factory tạo bộ dịch vụ nền tảng macOS.
/// Hiện tại ở giai đoạn Sub-Phase 1 (PM1.01) ủy quyền cho `MacBootstrapStub.create`;
/// các Sub-Phase 2 & 3 sẽ thay thế từng dịch vụ bằng implementation macOS thật.
module MacPlatformServicesFactory =

    /// Tạo bản ghi `PlatformServices` cho macOS.
    let create (notifications: INotificationService) : PlatformServices =
        MacBootstrapStub.create notifications
