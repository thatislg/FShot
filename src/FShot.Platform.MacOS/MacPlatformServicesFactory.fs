namespace FShot.Platform.MacOS

open FShot.Platform.Abstractions.Notifications
open FShot.Platform.Abstractions.Paths
open FShot.Platform.Abstractions.Platform
open FShot.Platform.MacOS.Environment
open FShot.Platform.MacOS.Paths

/// Factory tạo bộ dịch vụ nền tảng macOS.
/// Đã tích hợp `MacEnvironmentDetector` (PM2.01) và `MacPlatformPaths` (PM2.03);
/// các dịch vụ còn lại tạm dùng `MacBootstrapStub.create` và sẽ lần lượt được thay thế trong Sub-Phase 2 & 3.
module MacPlatformServicesFactory =

    /// Tạo bản ghi `PlatformServices` cho macOS.
    let create (notifications: INotificationService) : PlatformServices =
        let stub = MacBootstrapStub.create notifications
        { stub with
            Capabilities = MacEnvironmentDetector.detectCapabilities ()
            Paths = MacPlatformPaths() :> IPlatformPaths
        }
