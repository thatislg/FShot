namespace FShot.Platform.Abstractions.Notifications

/// Nội dung thông báo hệ thống.
/// Xem tài liệu 01_03_SystemIntegrationContracts.md, mục 5.
type NotificationPayload =
    {
      Title: string
      Body: string
      /// Khi có đường dẫn file, click thông báo sẽ gọi IFileExplorerService.RevealFile.
      SavedFilePath: string option
      IsError: bool
    }

/// Hợp đồng thông báo hệ thống (đa nền tảng).
type INotificationService =
    abstract Show: payload: NotificationPayload -> unit
