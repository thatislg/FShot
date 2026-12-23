# CoreContracts — Đặc tả Hợp đồng Màn hình, Chụp, Clipboard và Phím tắt

> Tài liệu này đặc tả chi tiết các kiểu dữ liệu và giao diện cốt lõi phục vụ luồng chụp màn hình trong `FShot.Platform.Abstractions`.

---

## 1. Màn hình & Tọa độ (`ScreenInfo` & `IScreenEnumerator`)

### 1.1 Chuyển `ScreenInfo` lên tầng Abstractions
Kiểu `ScreenInfo` hiện nằm trong `src/FShot.Platform.Win32/Screen/ScreenInfo.fs` chỉ phụ thuộc `FShot.Core.Geometry` (`Rect`, `Point`, `ScaleFactor`). Đưa `ScreenInfo` sang namespace `FShot.Platform.Abstractions.Screen` giúp `TrayIcon`, `LauncherWindow`, `CaptureOverlayWindow` dùng chung trên mọi OS:

- **Trường dữ liệu:**
  - `Index: int` — chỉ số màn hình tuần tự từ `0`.
  - `Name: string` — định danh hiển thị (ví dụ `DISPLAY1`, `DP-1`, `eDP-1`).
  - `IsPrimary: bool` — cờ màn hình chính.
  - `VirtualBounds: Rect` — tọa độ logical (DIP / Points) dùng cho kích thước cửa sổ Avalonia và bố cục tương đối giữa các màn hình.
  - `PhysicalBounds: Rect` — *(Bổ sung theo thiết kế Đa Màn Hình & Mixed-DPI)* tọa độ framebuffer vật lý gốc của OS (`rcMonitor` trên Win32 `PerMonitorV2`, `XRRMonitorInfo` trên Linux X11, `Screen.Bounds` trên Wayland, kích thước pixel thực trên macOS) dùng cho API chụp ảnh, `SetWindowPos` / `XMoveResizeWindow` và kiểm tra vị trí con trỏ vật lý mà không bị nhân đôi `ScaleFactor`.
  - `ScaleFactor: ScaleFactor` — hệ số DPI riêng của màn hình đó (ví dụ `1.0`, `1.25`, `1.5`, `2.0`).
- **Thuộc tính dẫn xuất giữ nguyên:** `PhysicalSize : int * int` và `Contains(point: Point) : bool`.
- **Tài liệu thiết kế chi tiết:** Xem `docs/MultiMonitor_ScreenPicker_And_PerScreen_DPI_Design.md` (Mục 4 & Mục 5).

### 1.2 Hợp đồng `IScreenEnumerator`
- `GetScreens() : ScreenInfo list` — trả về danh sách màn hình hiện có; nếu không đọc được từ hệ thống phải trả về danh sách rỗng (không ném exception).
- `GetVirtualScreenBounds() : Rect` — hợp (bounding box) của toàn bộ `VirtualBounds` các màn hình. Hỗ trợ tọa độ âm (`X < 0`, `Y < 0`) khi màn hình phụ đặt bên trái hoặc phía trên màn hình chính.
- `TryGetScreenAtCursor() : ScreenInfo option` — xác định màn hình đang chứa con trỏ chuột (trên Wayland khi không truy vấn được tọa độ con trỏ toàn cục sẽ trả về `None` hoặc màn hình đang active/primary).

---

## 2. Chụp màn hình (`ICaptureService`)

Giữ nguyên `FShot.Core.Domain.ICaptureService` làm hợp đồng chuẩn duy nhất cho mọi hệ điều hành:
- `CaptureScreenAsync(screenIndex: int) : Async<Result<CaptureResult, CaptureError>>`
- `CaptureCursorScreenAsync() : Async<Result<CaptureResult, CaptureError>>`
- `CaptureVirtualScreenAsync() : Async<Result<CaptureResult, CaptureError>>`
- `CaptureAllScreensAsync() : Async<Result<CaptureResult list, CaptureError>>` — *(Bổ sung theo thiết kế `MultiMonitor_ScreenPicker_And_PerScreen_DPI_Design.md`)* chụp đóng băng đồng thời tất cả các màn hình đang hoạt động ở đúng độ phân giải vật lý và `ScaleFactor` gốc của riêng từng màn hình (không ghép/downscale), phục vụ `ScreenPickerWindow` hiển thị ảnh preview thu nhỏ và chuyển tiếp 0ms sang overlay.

### Mở rộng nhỏ cho `CaptureError` (Tương thích ngược)
Trong `FShot.Core.Domain.CaptureError`, hiện đã có: `PermissionDenied | ScreenNotFound of int | CaptureApiNotAvailable | SurfaceIsEmpty | Unknown of string`.
- Cần bổ sung thêm case **`UserCancelled`** (đã được nhắc tới trong thiết kế Phase 1 `10_02_CaptureAdapter.md` và đặc biệt quan trọng trên **Linux Wayland Portal** khi người dùng nhấn *Cancel/Deny* trên hộp thoại `xdg-desktop-portal`).
- Khi nhận `Error CaptureError.UserCancelled`, `FShot.UI` hủy phiên chụp êm ái (không bật thông báo lỗi đỏ và không fallback sang `StubCaptureService`).

---

## 3. Clipboard (`IClipboardService`)

Trong Phase 1, `ClipboardService` dùng Win32 `OpenClipboard` + `CF_DIB` + format `"PNG"`. Trên Linux và macOS, cơ chế quản lý quyền sở hữu clipboard khác biệt (xem `04_04`), do đó hợp đồng trừu tượng hóa ở mức nghiệp vụ:

- **Kiểu lỗi `ClipboardError`:**
  - `ClipboardUnavailable of detail: string`
  - `ExternalToolMissing of toolName: string` (ví dụ thiếu `wl-copy` hoặc `xclip` khi chạy one-shot CLI không có cửa sổ)
  - `OperationFailed of detail: string`
- **Phương thức của `IClipboardService`:**
  - `SetImagePngAsync(pngBytes: byte[], rawResultOpt: CaptureResult option) : Async<Result<unit, ClipboardError>>`
    - `pngBytes` là định dạng chuẩn phổ quát (`image/png` trên Linux X11/Wayland, `NSPasteboardTypePNG` trên macOS, `"PNG"` trên Windows).
    - `rawResultOpt` cho phép backend Win32 tiếp tục ghi đồng thời cả `CF_DIB` lẫn `"PNG"` như Phase 1 để tương thích các app Windows cũ, trong khi Linux/macOS chỉ cần `pngBytes`.
  - `SetTextAsync(text: string) : Async<Result<unit, ClipboardError>>` — dùng cho tính năng copy đường dẫn file hoặc thông số tọa độ (`PrintGeometry`).

---

## 4. Phím tắt toàn cục (`IGlobalHotkeyService`)

Thống nhất mô hình phím tắt cấu hình được từ Phase 1 (`CaptureGui`, `CaptureFullScreen`, `CaptureScreenAtCursor`) sang hợp đồng đa nền tảng:

- **Kiểu `HotkeyAction`:**
  - `CaptureGui`
  - `CaptureFullScreen`
  - `CaptureScreenAtCursor`
- **Kiểu `HotkeyRegistrationStatus`:**
  - `Registered` — đăng ký thành công toàn bộ phím cấu hình.
  - `PartiallyRegistered of failedKeys: (HotkeyAction * string * string) list` — một số tổ hợp bị OS/ứng dụng khác chiếm.
  - `DelegatedToDesktopPortal` — quyền quản lý tổ hợp phím do Desktop Portal nắm giữ (Wayland `GlobalShortcuts`).
  - `UnsupportedByEnvironment of reason: string` — môi trường không hỗ trợ đăng ký từ app (cần user gán lệnh `fshot gui` trong cài đặt hệ thống).
- **Phương thức của `IGlobalHotkeyService` (kế thừa `IDisposable`):**
  - `Start(bindings: HotkeyBindings, onTriggered: HotkeyAction -> unit) : HotkeyRegistrationStatus`
  - `UpdateBindings(bindings: HotkeyBindings) : HotkeyRegistrationStatus` — hỗ trợ dynamic rebinding khi `config.json` thay đổi mà không cần khởi động lại daemon.
  - `Stop() : unit`
- **Tách riêng đặc thù Windows 11 Snipping Tool:**
  - Logic can thiệp registry `PrintScreenKeyForSnippingEnabled` chỉ nằm nội bộ trong `Win32GlobalHotkeyService` (hoặc một tùy chọn phụ trợ riêng của Windows), tuyệt đối không rò rỉ lên interface chung.
