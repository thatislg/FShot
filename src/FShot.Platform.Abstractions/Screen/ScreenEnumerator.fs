namespace FShot.Platform.Abstractions.Screen

open FShot.Core.Geometry

/// Hợp đồng liệt kê màn hình (đa nền tảng).
/// Xem tài liệu 01_02_CoreContracts.md, mục 1.2.
type IScreenEnumerator =
    /// Trả về danh sách màn hình hiện có; danh sách rỗng nếu không đọc được (không ném exception).
    abstract GetScreens: unit -> ScreenInfo list

    /// Bounding box của toàn bộ VirtualBounds (hỗ trợ tọa độ âm X/Y).
    abstract GetVirtualScreenBounds: unit -> Rect

    /// Xác định màn hình đang chứa con trỏ chuột (None nếu không truy vấn được).
    abstract TryGetScreenAtCursor: unit -> ScreenInfo option
