# Resume State — `PM3.01`

---

## Thông tin Session

- **Task vừa hoàn thành:** `PM3.01` — Triển khai `MacScreenEnumerator` (`CGDisplayBounds` + `NSScreen` scale/name/notch + `TryGetScreenAtCursor`).
- **Trạng thái:** `DONE` (**Sub-Phase 3: 1 / 9 — Tổng tiến độ: 15 / 29 (52%)**)
- **Task tiếp theo:** `PM3.02` — Bộ chuẩn hóa Pixel & Color Space (`Display P3` → `sRGB`, `BGRA8888`).
- **Tài liệu thiết kế cần đọc ở session mới:**
  - [02_02_ScreenCaptureAndColorSpace.md](file:///Users/lmo1720/Self-App/FShot/docs/2.Design/Phase3/02_MacOS_Capture_And_Overlay/02_02_ScreenCaptureAndColorSpace.md) (mục 3)
  - [03_30_SubPhase3_Capture_Overlay_Hotkeys_Progress.md](file:///Users/lmo1720/Self-App/FShot/docs/3.Progress/phaseMacOS/03_30_SubPhase3_Capture_Overlay_Hotkeys_Progress.md)

---

## Tóm tắt Thay đổi

- **Files mới tạo:**
  - [MacScreenEnumerator.fs](file:///Users/lmo1720/Self-App/FShot/src/FShot.Platform.MacOS/Screen/MacScreenEnumerator.fs): `MacDisplayDetail`, module thuần `MacCoordinateConversion` (quy đổi Top-Left ↔ Bottom-Left theo `PrimaryHeight`, `computeVirtualBounds`, `findScreenContaining`) và `MacScreenEnumerator` (không cache tĩnh, triển khai `IScreenEnumerator` + `GetDisplayDetails` + `TryGetPrimaryHeight`).
  - [MacScreenEnumeratorTests.fs](file:///Users/lmo1720/Self-App/FShot/tests/FShot.Platform.MacOS.Tests/MacScreenEnumeratorTests.fs): 8 unit/live tests cho quy đổi tọa độ, mixed-DPI, tọa độ âm, half-open bounds, liệt kê màn hình thực và `TryGetScreenAtCursor`.
  - [03_99_Resume_State_PM3.01.md](file:///Users/lmo1720/Self-App/FShot/docs/3.Progress/phaseMacOS/03_99_Resume_State_PM3.01.md).
- **Files hiện hữu đã sửa (đúng scope):**
  - [fshot_macos_shim.h](file:///Users/lmo1720/Self-App/FShot/src/FShot.Platform.MacOS/native/fshot_macos_shim.h), [fshot_macos_shim.m](file:///Users/lmo1720/Self-App/FShot/src/FShot.Platform.MacOS/native/fshot_macos_shim.m): thêm `FShotMacDisplayInfo`, `fshot_macos_get_displays` (`CGGetActiveDisplayList`, bỏ mirror bằng `CGDisplayMirrorsDisplay`, `CGDisplayBounds`, khớp `NSScreen` qua `NSScreenNumber`, đọc `backingScaleFactor`, `localizedName`, `safeAreaInsets.top`, `visibleFrame`) và `fshot_macos_get_cursor_position` (`CGEventCreate` + `CGEventGetLocation`).
  - [MacNative.fs](file:///Users/lmo1720/Self-App/FShot/src/FShot.Platform.MacOS/MacNative.fs): struct `RawMacDisplayInfo`, `NativeDisplayInfo`, wrapper `getDisplays` (decode UTF-8 an toàn từ `byte[128]`) và `getCursorPosition`.
  - [FShot.Platform.MacOS.fsproj](file:///Users/lmo1720/Self-App/FShot/src/FShot.Platform.MacOS/FShot.Platform.MacOS.fsproj), [MacPlatformServicesFactory.fs](file:///Users/lmo1720/Self-App/FShot/src/FShot.Platform.MacOS/MacPlatformServicesFactory.fs): nối `MacScreenEnumerator` vào `PlatformServices.Screens` và truyền cùng instance vào `StubCaptureService`.
  - [FShot.Platform.MacOS.Tests.fsproj](file:///Users/lmo1720/Self-App/FShot/tests/FShot.Platform.MacOS.Tests/FShot.Platform.MacOS.Tests.fsproj).
  - [03_00_MacOS_Progress_Overview.md](file:///Users/lmo1720/Self-App/FShot/docs/3.Progress/phaseMacOS/03_00_MacOS_Progress_Overview.md) & [03_30_SubPhase3_Capture_Overlay_Hotkeys_Progress.md](file:///Users/lmo1720/Self-App/FShot/docs/3.Progress/phaseMacOS/03_30_SubPhase3_Capture_Overlay_Hotkeys_Progress.md).
- **Kiểm tra Zero-Regression Windows/Linux:**
  - `git diff --stat src/FShot.Platform.Win32/ src/FShot.Platform.Linux/ src/FShot.Core/ src/FShot.Rendering.Skia/ src/FShot.Platform.Abstractions/ src/FShot.Platform.Common/` → **rỗng**.

---

## Kết quả Build & Test

- `./src/FShot.Platform.MacOS/native/build-shim.sh` → **PASS** (Mach-O 64-bit `arm64`, 0 warnings).
- `/Users/lmo1720/.dotnet/dotnet test tests/FShot.Platform.MacOS.Tests/FShot.Platform.MacOS.Tests.fsproj --no-restore` → **PASS (`64 / 64` tests, `0` failed, 336 ms, 0 warnings)**.

---

## Quyết định / Lưu ý Cho Session Tiếp Theo (`PM3.02`)

- `MacScreenEnumerator.GetDisplayDetails()` đã cung cấp sẵn `DisplayId`, `SafeAreaInsetTop` và `VisibleBounds` cho `PM3.03` (`ScreenCaptureKit`), `PM3.05` (`MacOverlayWindowPositioner`) và `PM3.07` (Notch).
- `MacCoordinateConversion` dùng `PrimaryHeight` (màn hình `CGDisplayIsMain` / origin `(0, 0)`) làm gốc quy đổi duy nhất giữa CoreGraphics Top-Left và AppKit Bottom-Left.
