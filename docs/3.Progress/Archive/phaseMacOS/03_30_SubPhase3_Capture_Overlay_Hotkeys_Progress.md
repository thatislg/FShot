# F-Shot macOS Progress — Sub-Phase 3: Capture, Overlay, Hotkeys & UX

- **Trạng thái:** DONE (9 / 9 tasks — 100%)
- **File tổng quan:** [03_00_MacOS_Progress_Overview.md](file:///Users/lmo1720/Self-App/FShot/docs/3.Progress/phaseMacOS/03_00_MacOS_Progress_Overview.md)
- **Mục tiêu nghiệm thu Sub-Phase 3:** Luồng đầy đủ **bấm phím tắt → chụp freeze-frame sắc nét 1:1 (đúng màu `sRGB`) → mở overlay trên đúng Space/Retina/Notch → copy/save/reveal Finder** hoạt động ổn định trên macOS.

> **Lưu ý:** Mỗi task được chia nhỏ để hoàn thành gọn trong **1 session**.

---

## Checklist Chi tiết (1 Task = 1 Session)

### `PM3.01` — `MacScreenEnumerator` (`CGDisplayBounds` + `NSScreen` + `TryGetScreenAtCursor`) — **DONE**
- **Thiết kế liên kết:**
  - [02_01_ScreenEnumerationAndCoordinates.md](file:///Users/lmo1720/Self-App/FShot/docs/2.Design/Phase3/02_MacOS_Capture_And_Overlay/02_01_ScreenEnumerationAndCoordinates.md)
- **Checklist:**
  - [x] Gọi `CGGetActiveDisplayList` + `CGDisplayBounds` lấy tọa độ logical points hệ **Top-Left** (bỏ màn mirror trùng).
  - [x] Đọc `backingScaleFactor`, `localizedName`, `safeAreaInsets.top` từ `NSScreen` qua native shim (khớp bằng `NSScreenNumber`).
  - [x] Triển khai `TryGetScreenAtCursor()` bằng `CGEventCreate` + `CGEventGetLocation`.
  - [x] Không cache tĩnh danh sách màn hình (hỗ trợ hot-plug / clamshell).
  - [x] Viết unit test kiểm tra hàm quy đổi Top-Left ↔ Bottom-Left với `PrimaryHeight` và tọa độ âm.

---

### `PM3.02` — Bộ chuẩn hóa Pixel & Color Space (`Display P3` → `sRGB`) — **DONE**
- **Thiết kế liên kết:**
  - [02_02_ScreenCaptureAndColorSpace.md](file:///Users/lmo1720/Self-App/FShot/docs/2.Design/Phase3/02_MacOS_Capture_And_Overlay/02_02_ScreenCaptureAndColorSpace.md) (mục 3)
- **Checklist:**
  - [x] Trong native shim, triển khai helper chuyển `CGImageRef` sang buffer `byte[]` `BGRA8888` (`premultipliedFirst | byteOrder32Little`) với đích `kCGColorSpaceSRGB`.
  - [x] Giải phóng chặt `CGContext` / `CGColorSpace` sau khi copy byte sang managed memory.
  - [x] Viết test kiểm chứng màu RGB thuần trên buffer đầu ra không bị lệch hoặc mất alpha (`0xFF`).

---

### `PM3.03` — `MacCaptureService` nhánh `ScreenCaptureKit` (`14+` & `12.3–13.x`) — **DONE**
- **Thiết kế liên kết:**
  - [02_02_ScreenCaptureAndColorSpace.md](file:///Users/lmo1720/Self-App/FShot/docs/2.Design/Phase3/02_MacOS_Capture_And_Overlay/02_02_ScreenCaptureAndColorSpace.md) (mục 1–2)
- **Checklist:**
  - [x] Kiểm tra `MacTccPermissionHelper.hasScreenCaptureAccess()` trước khi gọi `ScreenCaptureKit`.
  - [x] Nhánh macOS 14+: `SCScreenshotManager.captureImage` với `SCContentFilter` loại trừ `currentApplication`, `showsCursor = false`, `kCVPixelFormatType_32BGRA`.
  - [x] Nhánh macOS 12.3–13.x: `SCStream` single-frame (`queueDepth = 1`), dừng stream ngay sau frame đầu.
  - [x] Chuẩn hóa đầu ra về `sRGB` `BGRA8888` theo kích thước vật lý (`width * backingScaleFactor`); *lưu ý: kiểm chứng hình ảnh Retina thực tế sẽ thực hiện khi có quyền Screen Recording ở `PM4.06` QA*.

---

### `PM3.04` — Fallback `CGDisplayCreateImage`, ánh xạ `CaptureError` & chụp đa màn hình — **DONE**
- **Thiết kế liên kết:**
  - [02_02_ScreenCaptureAndColorSpace.md](file:///Users/lmo1720/Self-App/FShot/docs/2.Design/Phase3/02_MacOS_Capture_And_Overlay/02_02_ScreenCaptureAndColorSpace.md) (mục 1, 4)
- **Checklist:**
  - [x] Triển khai nhánh fallback `CGDisplayCreateImage(displayId)` khi macOS < 12.3 hoặc `ScreenCaptureKit` lỗi khởi tạo.
  - [x] Ánh xạ đầy đủ lỗi về `CaptureError` (`PermissionDenied`, `UserCancelled`, `ScreenNotFound`, `SurfaceIsEmpty`, `CaptureApiNotAvailable`, `Unknown`).
  - [x] Triển khai `CaptureVirtualScreenAsync()` chụp song song các display active cho cùng thời điểm freeze-frame.
  - [x] Kiểm tra thiếu quyền Screen Recording trả `PermissionDenied` sạch sẽ (không fallback sang ảnh wallpaper rỗng).

---

### `PM3.05` — `MacOverlayWindowPositioner` (Window Level, Spaces & Bottom-Left Frame) — **DONE**
- **Thiết kế liên kết:**
  - [02_03_OverlaySpacesAndNotch.md](file:///Users/lmo1720/Self-App/FShot/docs/2.Design/Phase3/02_MacOS_Capture_And_Overlay/02_03_OverlaySpacesAndNotch.md) (mục 2)
  - [001_MacOS_Platform_Investigation.md](file:///Users/lmo1720/Self-App/FShot/docs/1.Investigation/Phase3/001_MacOS_Platform_Investigation.md) (PoC #3)
- **Checklist:**
  - [x] Trong native shim, áp dụng cho `NSWindow`: `level = NSScreenSaverWindowLevel`, `collectionBehavior = CanJoinAllSpaces | FullScreenAuxiliary | Stationary | IgnoresCycle`, borderless/no shadow.
  - [x] Quy đổi frame từ Top-Left sang Bottom-Left dựa trên `PrimaryHeight` và phủ kín `screen.frame` (gồm cả menu bar & Dock).
  - [x] Cài đặt `IOverlayWindowPositioner.ApplyVirtualBounds` nhận handle từ `Window.TryGetPlatformHandle()` (không dùng reflection).

---

### `PM3.06` — Điều phối Per-Monitor Fullscreen Overlay trên macOS — **DONE**
- **Thiết kế liên kết:**
  - [02_03_OverlaySpacesAndNotch.md](file:///Users/lmo1720/Self-App/FShot/docs/2.Design/Phase3/02_MacOS_Capture_And_Overlay/02_03_OverlaySpacesAndNotch.md) (mục 1)
  - [01_04_OverlayHostStrategy.md](file:///Users/lmo1720/Self-App/FShot/docs/2.Design/Phase2/01_Platform_Abstractions/01_04_OverlayHostStrategy.md) *(kế thừa thiết kế)*
- **Checklist:**
  - [x] Khi `HasSeparateSpaces = true`, lập kế hoạch N cửa sổ Fullscreen theo từng màn hình với `CaptureResult` đúng `backingScaleFactor` của màn hình đó (`MacOverlayPlanner` + `MacOverlayCoordinator`).
  - [x] Kích hoạt focus cho cửa sổ trên màn hình chứa con trỏ chuột (fallback màn chính nếu không đọc được cursor), và đóng đồng loạt qua `MacOverlaySession`.
  - [x] Xác nhận `CaptureOverlayWindow` đã gọi trực tiếp `PlatformRuntime.current().OverlayPositioner.ApplyVirtualBounds(...)` (0 thay đổi ở `FShot.UI`); *lưu ý: kiểm thử Fullscreen Space thực tế sẽ thực hiện ở `PM4.06` QA*.

---

### `PM3.07` — Xử lý vùng khuyết camera (Notch) & Auto-Hide Menu Bar/Dock — **DONE**
- **Thiết kế liên kết:**
  - [02_03_OverlaySpacesAndNotch.md](file:///Users/lmo1720/Self-App/FShot/docs/2.Design/Phase3/02_MacOS_Capture_And_Overlay/02_03_OverlaySpacesAndNotch.md) (mục 3–4)
- **Checklist:**
  - [x] Cung cấp giá trị `safeAreaInsets.top` theo màn hình (`MacNotchLayoutHelper`) và clamp tọa độ toolbar/hint để không bị notch che khi kéo vùng chọn sát mép trên.
  - [x] Đảm bảo cấu hình overlay (`NSScreenSaverWindowLevel` phủ kín `screen.frame`) chặn hover zone của *Auto-hide menu bar & Dock*; *kiểm chứng trực quan trên MacBook có notch sẽ thực hiện ở `PM4.06` QA*.

---

### `PM3.08` — `MacGlobalHotkeyService` (Carbon `RegisterEventHotKey`) — **DONE**
- **Thiết kế liên kết:**
  - [03_01_GlobalHotkeysStrategy.md](file:///Users/lmo1720/Self-App/FShot/docs/2.Design/Phase3/03_MacOS_Hotkeys_And_UI_Adaptation/03_01_GlobalHotkeysStrategy.md)
  - [001_MacOS_Platform_Investigation.md](file:///Users/lmo1720/Self-App/FShot/docs/1.Investigation/Phase3/001_MacOS_Platform_Investigation.md) (PoC #4)
- **Checklist:**
  - [x] Bảng ánh xạ tường minh `KeyModifiers` → `cmdKey`/`shiftKey`/`optionKey`/`controlKey` và `LogicalHotkeyKey` → `kVK_*` (không giả định mã ANSI liên tiếp).
  - [x] Đăng ký qua Carbon `RegisterEventHotKey` + `InstallEventHandler` với signature `'FSHt'` (không cần quyền Accessibility).
  - [x] Xử lý `PrintScreen` êm ái (báo `PartiallyRegistered`), định nghĩa default `Cmd+Shift+X` tránh xung đột `Cmd+Shift+3/4/5`.
  - [x] Bỏ qua unregister/register lại nếu binding không đổi khi `UpdateBindings` được gọi; dọn sạch khi `Stop()`/`Dispose()`.
  - [x] Viết unit test kiểm tra ánh xạ modifier/keycode và logic skip-if-unchanged.

---

### `PM3.09` — Tinh chỉnh UX macOS cô lập (Menu bar template icon, `LSUIElement`, `Cmd`, Font) — **DONE**
- **Thiết kế liên kết:**
  - [03_02_MinimalUiAndBuildIntegration.md](file:///Users/lmo1720/Self-App/FShot/docs/2.Design/Phase3/03_MacOS_Hotkeys_And_UI_Adaptation/03_02_MinimalUiAndBuildIntegration.md) (mục 3)
- **Checklist:**
  - [x] Bổ sung icon menu bar đơn sắc (template image) trong tài sản macOS (`packaging/macos/icons/fshot-menubar-Template.{svg,png}` & `@2x.png`) — không sửa icon Windows/Linux.
  - [x] Thêm `MacUxHelpers` chuẩn hóa nhãn `Cmd`/`Option`/`Control`/`Shift` (`⌘`/`⌥`/`⌃`/`⇧`), cờ `LSUIElement = true` và font fallback macOS (`Inter`, `SF Pro Text`, `Hiragino Sans`, `PingFang SC`).
  - [x] Build sạch `FShot.UI` (0 warnings, 0 errors); *kiểm tra trực quan `SettingsWindow`/`AboutWindow`/`TextTool` (`vi`/`ja`) trên máy Mac thực tế sẽ chốt ở `PM4.06` QA*.
