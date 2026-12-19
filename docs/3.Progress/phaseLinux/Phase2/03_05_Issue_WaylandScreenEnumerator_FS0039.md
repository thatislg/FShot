# ISSUE — WaylandScreenEnumerator: FS0039 trên `AvaloniaLocator.Current` (Avalonia 12.1.2)

> Trạng thái: **ĐÃ GIẢI QUYẾT (RESOLVED)** — Build xanh + thêm 5 unit tests pass.
> Ngày phát hiện & xử lý: 2026-12-19.
> Liên quan: `03_04_SubPhase2_Resume_State.md`, `WaylandScreenEnumerator.fs`, `WaylandPortalCaptureService.fs`.

---

## 1. Bối cảnh & Triệu chứng ban đầu

- UI đã chạy được trên máy thật (KDE Plasma Wayland): tray icon, overlay, notification OK.
- Khi viết `src/FShot.Platform.Linux/Wayland/WaylandScreenEnumerator.fs` gọi `AvaloniaLocator.CurrentMutable.GetService<IScreenImpl>()`, trình biên dịch F# báo lỗi:

```text
error FS0039: The type 'AvaloniaLocator' does not define the field, constructor or member 'Current'
error FS0039: The type 'AvaloniaLocator' does not define the field, constructor or member 'CurrentMutable'
```

---

## 2. Phân tích lại Nguyên nhân gốc (Đính chính từ PE Metadata thực tế)

Kiểm tra trực tiếp bảng `MethodDef` trong `ref/net8.0/` so với `lib/net8.0/` của gói NuGet **Avalonia 12.1.2**:

1. **Bản chất thật của `FS0039` (không phải do `[Obsolete]` hay `[EditorBrowsable]`):**
   - Trong `lib/net8.0/Avalonia.Base.dll`, `AvaloniaLocator.get_Current` và `get_CurrentMutable` có cờ `Public`.
   - Tuy nhiên, hệ thống `[PrivateApi]` của Avalonia 12 khi sinh **Reference Assembly (`ref/net8.0/Avalonia.Base.dll`)** đã **hạ quyền truy cập IL xuống `MethodAttributes.Assembly` (`internal`)**. Vì compiler biên dịch dựa trên `ref/`, F# báo `FS0039`.
2. **Vì sao `IScreenImpl` (Phương án B cũ) cũng không dùng được:**
   - Trong `ref/net8.0/Avalonia.Controls.dll`, toàn bộ phương thức của `Avalonia.Platform.IScreenImpl` (`get_AllScreens`, `get_ScreenCount`, `ScreenFromPoint`...) **cũng bị hạ xuống `Assembly` (`internal`)**. Truyền `IScreenImpl` qua constructor vẫn sẽ nổ `FS0039` tại `impl.AllScreens`.
   - Chỉ có **`TopLevel.Screens` / `WindowBase.Screens`** (trả về `Avalonia.Controls.Screens` với `All`, `Primary`, `ScreenCount`) và **`Avalonia.Platform.Screen`** (`Bounds`, `Scaling`, `IsPrimary`, `DisplayName`) là **Public API hợp lệ**.
3. **Các điểm mù vòng đời & lỗi dây chuyền phát hiện thêm:**
   - `Application.Current` và `IClassicDesktopStyleApplicationLifetime` **không có** property `.Screens` — bắt buộc phải đọc qua một `Window` trên `Dispatcher.UIThread` (khi daemon ở Tray chưa mở cửa sổ nào thì cần một lazy unshown probe `Window`, còn ở chế độ Headless CLI `fshot full -c` khi `Application.Current = null` thì cần fallback sang `X11ScreenEnumerator` qua XWayland `$DISPLAY`).
   - `Avalonia.Desktop` 12.1.2 trên Linux thực chất vận hành qua `Avalonia.X11` (XWayland trên KDE Wayland).
   - Trong `WaylandPortalCaptureService.fs` tồn tại 3 lỗi dây chuyền:
     1. Vứt ảnh hợp lệ báo `SurfaceIsEmpty` khi `screens` rỗng (pure Wayland headless CLI).
     2. Hardcode `ScaleFactor = 1.0` trong `captureVirtual` gây lệch vùng crop trên màn hình KDE Wayland HiDPI (`125%`/`150%`/`200%`).
     3. `CaptureScreenAsync(screenIndex)` gán lại `full.Pixels` nguyên khối mà chưa crop mảng byte tại offset `(slice.SrcX, slice.SrcY)` cho màn hình thứ 2 trở đi.

---

## 3. Giải pháp đã thực thi

1. **`src/FShot.Platform.Linux/Wayland/WaylandScreenEnumerator.fs`:**
   - Bỏ hoàn toàn `AvaloniaLocator` và `IScreenImpl`.
   - Đọc màn hình qua Public API `WindowBase.Screens.All` một cách thread-safe trên `Dispatcher.UIThread` (ưu tiên `desktop.MainWindow` / `desktop.Windows`, nếu daemon chưa mở cửa sổ nào thì tạo 1 lazy probe `Window` ẩn không gọi `Show()`).
   - Tự động fallback sang `X11ScreenEnumerator` khi chạy Headless CLI (`Application.Current = null` nhưng có `$DISPLAY`).
   - `TryGetScreenAtCursor()` fallback an toàn về màn hình đầu tiên khi Wayland không đặt cờ `IsPrimary`.
2. **`src/FShot.Platform.Linux/Wayland/WaylandPortalCaptureService.fs` (`WaylandPortalBitmap`):**
   - Khi `screens` rỗng (pure Wayland headless): fallback `VirtualBounds = (0, 0, w, h)` thay vì lỗi `SurfaceIsEmpty`.
   - Tính `ScaleFactor = float w / bounds.Width` chuẩn xác cho màn hình HiDPI / Fractional Scaling.
   - Bổ sung `cropScreenCaptureResult` cắt đúng mảng pixel BGRA32 theo `(SrcX, SrcY, SrcWidth, SrcHeight)` cho từng màn hình.
3. **`tests/FShot.Platform.Linux.Tests/WaylandScreenEnumeratorTests.fs`:**
   - Bổ sung 5 unit tests bao phủ fractional scaling `1.5`, fallback Headless CLI, `IsPrimary = false`, HiDPI `ScaleFactor` và crop pixel màn hình thứ hai.
