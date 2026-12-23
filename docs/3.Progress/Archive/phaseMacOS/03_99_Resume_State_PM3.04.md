# Resume State — `PM3.04`

---

## Thông tin Session

- **Task vừa hoàn thành:** `PM3.04` — Fallback `CGDisplayCreateImage`, ánh xạ đầy đủ `CaptureError` & chụp song song đa màn hình (`CaptureVirtualScreenAsync()`).
- **Trạng thái:** `DONE` (**Sub-Phase 3: 4 / 9 — Tổng tiến độ: 18 / 29 (62%)**)
- **Task tiếp theo:** `PM3.05` — `MacOverlayWindowPositioner` (`NSScreenSaverWindowLevel`, `CanJoinAllSpaces | FullScreenAuxiliary`, quy đổi Bottom-Left).
- **Tài liệu thiết kế cần đọc ở session mới:**
  - [02_03_OverlaySpacesAndNotch.md](file:///Users/lmo1720/Self-App/FShot/docs/2.Design/Phase3/02_MacOS_Capture_And_Overlay/02_03_OverlaySpacesAndNotch.md) (mục 2)
  - [03_30_SubPhase3_Capture_Overlay_Hotkeys_Progress.md](file:///Users/lmo1720/Self-App/FShot/docs/3.Progress/phaseMacOS/03_30_SubPhase3_Capture_Overlay_Hotkeys_Progress.md)

---

## Tóm tắt Thay đổi

- **Files hiện hữu đã sửa (đúng scope):**
  - [fshot_macos_shim.h](file:///Users/lmo1720/Self-App/FShot/src/FShot.Platform.MacOS/native/fshot_macos_shim.h), [fshot_macos_shim.m](file:///Users/lmo1720/Self-App/FShot/src/FShot.Platform.MacOS/native/fshot_macos_shim.m): thêm `fshot_macos_capture_display_cg` (`CGDisplayCreateImage`, vẫn kiểm tra `CGPreflightScreenCaptureAccess()` trước để không trả ảnh wallpaper rỗng, tái sử dụng `fshot_write_cgimage_checked`, 0 warning).
  - [MacNative.fs](file:///Users/lmo1720/Self-App/FShot/src/FShot.Platform.MacOS/MacNative.fs): P/Invoke `fshot_macos_capture_display_cg` + wrapper `captureDisplayCg`.
  - [MacCaptureService.fs](file:///Users/lmo1720/Self-App/FShot/src/FShot.Platform.MacOS/Capture/MacCaptureService.fs): thêm `MacCaptureErrorMapper.shouldFallbackToCg` (chỉ fallback khi `ApiUnavailable`/`Unknown`, không fallback khi `PermissionDenied`/`UserCancelled`), `MacVirtualScreenStitcher.stitch` (hỗ trợ tọa độ âm & mixed-DPI), fallback `CGDisplayCreateImage` và chụp song song đa màn hình qua `Async.Parallel` trong `CaptureVirtualScreenAsync()`.
  - [MacCaptureServiceTests.fs](file:///Users/lmo1720/Self-App/FShot/tests/FShot.Platform.MacOS.Tests/MacCaptureServiceTests.fs): mở rộng lên 7 tests (thêm test fallback CG, không fallback khi denied/cancelled, stitch đa màn hình mixed-DPI tọa độ âm, đủ 6 `CaptureError`).
  - [03_00_MacOS_Progress_Overview.md](file:///Users/lmo1720/Self-App/FShot/docs/3.Progress/phaseMacOS/03_00_MacOS_Progress_Overview.md) & [03_30_SubPhase3_Capture_Overlay_Hotkeys_Progress.md](file:///Users/lmo1720/Self-App/FShot/docs/3.Progress/phaseMacOS/03_30_SubPhase3_Capture_Overlay_Hotkeys_Progress.md).
- **Files mới tạo:**
  - [03_99_Resume_State_PM3.04.md](file:///Users/lmo1720/Self-App/FShot/docs/3.Progress/phaseMacOS/03_99_Resume_State_PM3.04.md).
- **Kiểm tra Zero-Regression Windows/Linux:**
  - `git diff --stat src/FShot.Platform.Win32/ src/FShot.Platform.Linux/ src/FShot.Core/ src/FShot.Rendering.Skia/ src/FShot.Platform.Abstractions/ src/FShot.Platform.Common/` → **rỗng**.

---

## Kết quả Build & Test

- `./src/FShot.Platform.MacOS/native/build-shim.sh` → **PASS** (Mach-O 64-bit `arm64`, 0 warnings).
- `/Users/lmo1720/.dotnet/dotnet test tests/FShot.Platform.MacOS.Tests/FShot.Platform.MacOS.Tests.fsproj --no-restore` → **PASS (`74 / 74` tests, `0` failed, 389 ms, 0 warnings)**.

---

## Quyết định / Lưu ý Cho Session Tiếp Theo (`PM3.05`)

- Tầng chụp màn hình (`PM3.01`–`PM3.04`) đã hoàn chỉnh: `MacScreenEnumerator`, `MacColorSpaceConverter`, `MacCaptureService` (`SCScreenshotManager` 14+, `SCStream` 12.3–13.x, fallback `CGDisplayCreateImage`, parallel multi-monitor stitcher).
- Session tiếp theo chuyển sang tầng overlay: `MacOverlayWindowPositioner` (`PM3.05`).
