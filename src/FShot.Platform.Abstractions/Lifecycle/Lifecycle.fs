namespace FShot.Platform.Abstractions.Lifecycle

open System
open System.Threading

/// Message IPC gửi từ instance thứ hai sang instance đang chạy.
/// Xem tài liệu 01_03_SystemIntegrationContracts.md, mục 2.
type IpcMessage =
    {
      Arguments: string[]
      Timestamp: DateTime
      /// Thư mục làm việc của lệnh gọi; hữu ích để daemon phân giải đường dẫn tương đối (vd `-p ./shot.png`).
      WorkingDirectory: string option
    }

    static member Create(args: string[]) =
        {
          Arguments = args
          Timestamp = DateTime.UtcNow
          WorkingDirectory = None
        }

/// Kết quả kiểm tra single-instance.
/// Xem tài liệu 01_03_SystemIntegrationContracts.md, mục 2.
type SingleInstanceResult =
    /// Instance đầu tiên; `lease` giữ khóa sống suốt vòng đời daemon (Dispose khi thoát).
    | FirstInstance of lease: IDisposable
    /// Đã gửi IpcMessage thành công sang daemon; tiến trình hiện tại thoát mã 0.
    | SecondaryInstanceForwarded
    /// Chạy độc lập (khi `--allow-multiple` hoặc fallback an toàn).
    | MultipleAllowed

/// Hợp đồng single-instance & IPC (đa nền tảng).
type ISingleInstanceService =
    abstract Enforce:
        args: string[] *
        allowMultiple: bool *
        cancellationToken: CancellationToken *
        onCommandReceived: (IpcMessage -> unit) ->
            SingleInstanceResult
