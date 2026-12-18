namespace FShot.Platform.Abstractions.Clipboard

open FShot.Core.Domain

/// Lỗi khi thao tác clipboard (đa nền tảng).
/// Xem tài liệu 01_02_CoreContracts.md, mục 3.
type ClipboardError =
    /// Clipboard hệ thống không khả dụng tại thời điểm gọi.
    | ClipboardUnavailable of detail: string
    /// Thiếu công cụ ngoài (vd wl-copy / xclip) khi chạy one-shot CLI không có cửa sổ.
    | ExternalToolMissing of toolName: string
    /// Thao tác thất bại với lý do chi tiết.
    | OperationFailed of detail: string

/// Hợp đồng sao chép ảnh / văn bản vào clipboard (đa nền tảng).
/// Xem tài liệu 01_02_CoreContracts.md, mục 3.
type IClipboardService =
    /// Sao chép ảnh PNG. `rawResultOpt` cho phép backend Win32 ghi thêm CF_DIB
    /// để tương thích app cũ; Linux/macOS chỉ cần `pngBytes`.
    abstract SetImagePngAsync: pngBytes: byte[] * rawResultOpt: CaptureResult option -> Async<Result<unit, ClipboardError>>

    /// Sao chép chuỗi văn bản (copy đường dẫn file / tọa độ PrintGeometry).
    abstract SetTextAsync: text: string -> Async<Result<unit, ClipboardError>>
