# F-Shot macOS Progress — Sub-Phase 3: Capture, Overlay, Hotkeys & UX

- **Trạng thái:** NOT STARTED (0 / 9 tasks)
- **File tổng quan:** [03_00_MacOS_Progress_Overview.md](file:///Users/lmo1720/Self-App/FShot/docs/3.Progress/phaseMacOS/03_00_MacOS_Progress_Overview.md)
- **Mục tiêu nghiệm thu Sub-Phase 3:** Luồng đầy đủ **bấm phím tắt → chụp freeze-frame sắc nét 1:1 (đúng màu `sRGB`) → mở overlay trên đúng Space/Retina/Notch → copy/save/reveal Finder** hoạt động ổn định trên macOS.

> **Lưu ý:** Mỗi task được chia nhỏ để hoàn thành gọn trong **1 session**.

---

## Checklist Chi tiết (1 Task = 1 Session)

### `PM3.01` — `MacScreenEnumerator` (`CGDisplayBounds` + `NSScreen` + `TryGetScreenAtCursor`)
- **Thiết kế liên kết:**
  - [02_01_ScreenEnumerationAndCoordinates.md](file:///Users/lmo1720/Self-App/FShot/docs/2.Design/Phase3/02_MacOS_Capture_And_Overlay/02_01_ScreenEnumerationAndCoordinates.md)
- **Checklist:**
  - [ ] Gọi `CGGetActiveDisplayList` + `CGDisplayBounds` lấy tọa độ logical points hệ **Top-Left** (bỏ màn mirror trùng).
  - [ ] Đọc `backingScaleFactor`, `localizedName`, `safeAreaInsets.top` từ `NSScreen` qua native shim (khớp bằng `NSScreenNumber`).
  - [ ] Triển khai `TryGetScreenAtCursor()` bằng `CGEventCreate` + `CGEventGetLocation`.
  - [ ] Không cache tĩnh danh sách màn hình (hỗ trợ hot-plug / clamshell).
  - [ ] Viết unit test kiểm tra hàm quy đổi Top-Left ↔ Bottom-Left với `PrimaryHeight` và tọa độ âm.

---

### `PM3.02` — Bộ chuẩn hóa Pixel & Color Space (`Display P3` → `sRGB`)
- **Thiết kế liên kết:**
  - [02_02_ScreenCaptureAndColorSpace.md](file:///Users/lmo1720/Self-App/FShot/docs/2.Design/Phase3/02_MacOS_Capture_And_Overlay/02_02_ScreenCaptureAndColorSpace.md) (mục 3)
- **Checklist:**
  - [ ] Trong native shim, triển khai helper chuyển `CGImageRef` sang buffer `byte[]` `BGRA8888` (`premultipliedFirst | byteOrder32Little`) với đích `kCGColorSpaceSRGB`.
  - [ ] Giải phóng chặt `CGContext` / `CGColorSpace` sau khi copy byte sang managed memory.
  - [ ] Viết test kiểm chứng màu RGB thuần trên buffer đầu ra không bị lệch hoặc mất alpha (`0xFF`).

---

### `PM3.03` — `MacCaptureService` nhánh `ScreenCaptureKit` (`14+` & `12.3–13.x`)
- **Thiết kế liên kết:**
  - [02_02_ScreenCaptureAndColorSpace.md](file:///Users/lmo1720/Self-App/FShot/docs/2.Design/Phase3/02_MacOS_Capture_And_Overlay/02_02_ScreenCaptureAndColorSpace.md) (mục 1–2)
- **Checklist:**
  - [ ] Kiểm tra `MacTccPermissionHelper.hasScreenCaptureAccess()` trước khi gọi `ScreenCaptureKit`.
  - [ ] Nhánh macOS 14+: `SCScreenshotManager.captureImage` với `SCContentFilter` loại trừ `currentApplication`, `showsCursor = false`, `kCVPixelFormatType_32BGRA`.
  - [ ] Nhánh macOS 12.3–13.x: `SCStream` single-frame (`queueDepth = 1`), dừng stream ngay sau frame đầu.
  - [ ] Verify trên màn Retina `2x`: ảnh ra đúng kích thước vật lý (`width * backingScaleFactor`).

---

### `PM3.04` — Fallback `CGDisplayCreateImage`, ánh xạ `CaptureError` & chụp đa màn hình
- **Thiết kế liên kết:**
  - [02_02_ScreenCaptureAndColorSpace.md](file:///Users/lmo1720/Self-App/FShot/docs/2.Design/Phase3/02_MacOS_Capture_And_Overlay/02_02_ScreenCaptureAndColorSpace.md) (mục 1, 4)
- **Checklist:**
  - [ ] Triển khai nhánh fallback `CGDisplayCreateImage(displayId)` khi macOS < 12.3 hoặc `ScreenCaptureKit` lỗi khởi tạo.
  - [ ] Ánh xạ đầy đủ lỗi về `CaptureError` (`PermissionDenied`, `UserCancelled`, `ScreenNotFound`, `SurfaceIsEmpty`, `CaptureApiNotAvailable`, `Unknown`).
  - [ ] Triển khai `CaptureVirtualScreenAsync()` chụp song song các display active cho cùng thời điểm freeze-frame.
  - [ ] Verify khi chưa cấp quyền Screen Recording: trả `PermissionDenied` sạch sẽ, không trả ảnh wallpaper rỗng.

---

### `PM3.05` — `MacOverlayWindowPositioner` (Window Level, Spaces & Bottom-Left Frame)
- **Thiết kế liên kết:**
  - [02_03_OverlaySpacesAndNotch.md](file:///Users/lmo1720/Self-App/FShot/docs/2.Design/Phase3/02_MacOS_Capture_And_Overlay/02_03_OverlaySpacesAndNotch.md) (mục 2)
  - [001_MacOS_Platform_Investigation.md](file:///Users/lmo1720/Self-App/FShot/docs/1.Investigation/Phase3/001_MacOS_Platform_Investigation.md) (PoC #3)
- **Checklist:**
  - [ ] Trong native shim, áp dụng cho `NSWindow`: `level = NSScreenSaverWindowLevel`, `collectionBehavior = CanJoinAllSpaces | FullScreenAuxiliary | Stationary | IgnoresCycle`, borderless/no shadow.
  - [ ] Quy đổi frame từ Top-Left sang Bottom-Left dựa trên `PrimaryHeight` và phủ kín `screen.frame` (gồm cả menu bar & Dock).
  - [ ] Cài đặt `IOverlayWindowPositioner.ApplyVirtualBounds` nhận handle từ `Window.TryGetPlatformHandle()` (không dùng reflection).

---

### `PM3.06` — Điều phối Per-Monitor Fullscreen Overlay trên macOS
- **Thiết kế liên kết:**
  - [02_03_OverlaySpacesAndNotch.md](file:///Users/lmo1720/Self-App/FShot/docs/2.Design/Phase3/02_MacOS_Capture_And_Overlay/02_03_OverlaySpacesAndNotch.md) (mục 1)
  - [01_04_OverlayHostStrategy.md](file:///Users/lmo1720/Self-App/FShot/docs/2.Design/Phase2/01_Platform_Abstractions/01_04_OverlayHostStrategy.md) *(kế thừa thiết kế)*
- **Checklist:**
  - [ ] Khi `HasSeparateSpaces = true`, mở N cửa sổ Fullscreen theo từng màn hình với `CaptureResult` đúng `backingScaleFactor` của màn hình đó.
  - [ ] Kích hoạt focus cho cửa sổ trên màn hình chứa con trỏ chuột (bấm `Esc` ăn ngay không cần click thêm).
  - [ ] Kiểm thử với ứng dụng đang chạy macOS Fullscreen Space (overlay hiện đúng Space hiện tại, không nhảy Space).

---

### `PM3.07` — Xử lý vùng khuyết camera (Notch) & Auto-Hide Menu Bar/Dock
- **Thiết kế liên kết:**
  - [02_03_OverlaySpacesAndNotch.md](file:///Users/lmo1720/Self-App/FShot/docs/2.Design/Phase3/02_MacOS_Capture_And_Overlay/02_03_OverlaySpacesAndNotch.md) (mục 3–4)
- **Checklist:**
  - [ ] Cung cấp giá trị `safeAreaInsets.top` theo màn hình và đảm bảo toolbar không bị notch che khi kéo vùng chọn sát mép trên.
  - [ ] Verify với chế độ *Auto-hide menu bar & Dock*: rê chuột sát mép khi đang kéo chọn không làm menu bar/Dock bật lên che overlay.

---

### `PM3.08` — `MacGlobalHotkeyService` (Carbon `RegisterEventHotKey`)
- **Thiết kế liên kết:**
  - [03_01_GlobalHotkeysStrategy.md](file:///Users/lmo1720/Self-App/FShot/docs/2.Design/Phase3/03_MacOS_Hotkeys_And_UI_Adaptation/03_01_GlobalHotkeysStrategy.md)
  - [001_MacOS_Platform_Investigation.md](file:///Users/lmo1720/Self-App/FShot/docs/1.Investigation/Phase3/001_MacOS_Platform_Investigation.md) (PoC #4)
- **Checklist:**
  - [ ] Bảng ánh xạ tường minh `KeyModifiers` → `cmdKey`/`shiftKey`/`optionKey`/`controlKey` và `LogicalHotkeyKey` → `kVK_*` (không giả định mã ANSI liên tiếp).
  - [ ] Đăng ký qua Carbon `RegisterEventHotKey` + `InstallEventHandler` với signature `'FSHt'` (không cần quyền Accessibility).
  - [ ] Xử lý `PrintScreen` êm ái (báo `PartiallyRegistered`), áp default `Cmd+Shift+X` tránh xung đột `Cmd+Shift+3/4/5`.
  - [ ] Bỏ qua unregister/register lại nếu binding không đổi khi `UpdateBindings` được gọi; dọn sạch khi `Stop()`/`Dispose()`.
  - [ ] Viết unit test kiểm tra ánh xạ modifier/keycode và logic skip-if-unchanged.

---

### `PM3.09` — Tinh chỉnh UX macOS cô lập (Menu bar template icon, `LSUIElement`, `Cmd`, Font)
- **Thiết kế liên kết:**
  - [03_02_MinimalUiAndBuildIntegration.md](file:///Users/lmo1720/Self-App/FShot/docs/2.Design/Phase3/03_MacOS_Hotkeys_And_UI_Adaptation/03_02_MinimalUiAndBuildIntegration.md) (mục 3)
- **Checklist:**
  - [ ] Bổ sung icon menu bar đơn sắc (template image) trong tài sản macOS — không sửa icon Windows/Linux.
  - [ ] Kiểm tra hiển thị nhãn `Cmd`/`Option`/`Control` trên `SettingsWindow` / `AboutWindow`.
  - [ ] Kiểm tra `TextTool` và giao diện `vi`/`ja` trên macOS (không lỗi font/ô vuông).
