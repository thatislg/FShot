# Resume State — `PM3.03`

---

## Thông tin Session

- **Task vừa hoàn thành:** `PM3.03` — `MacCaptureService` nhánh `ScreenCaptureKit` (`SCScreenshotManager` 14+ & `SCStream` 12.3–13.x).
- **Trạng thái:** `DONE` (**Sub-Phase 3: 3 / 9 — Tổng tiến độ: 17 / 29 (59%)**)
- **Task tiếp theo:** `PM3.04` — Fallback `CGDisplayCreateImage`, ánh xạ đầy đủ `CaptureError` và chụp song song đa màn hình.
- **Tài liệu thiết kế cần đọc ở session mới:**
  - [02_02_ScreenCaptureAndColorSpace.md](file:///Users/lmo1720/Self-App/FShot/docs/2.Design/Phase3/02_MacOS_Capture_And_Overlay/02_02_ScreenCaptureAndColorSpace.md) (mục 1, 4)
  - [03_30_SubPhase3_Capture_Overlay_Hotkeys_Progress.md](file:///Users/lmo1720/Self-App/FShot/docs/3.Progress/phaseMacOS/03_30_SubPhase3_Capture_Overlay_Hotkeys_Progress.md)

---

## Tóm tắt Thay đổi

- **Files mới tạo:**
  - [MacCaptureService.fs](file:///Users/lmo1720/Self-App/FShot/src/FShot.Platform.MacOS/Capture/MacCaptureService.fs): `MacCaptureErrorMapper` và `MacCaptureService` triển khai `ICaptureService` (kiểm tra GUI session & TCC Screen Recording, xử lý `CaptureErrBufferTooSmall` retry, trả `PixelFormat.Bgra32`).
  - [MacCaptureServiceTests.fs](file:///Users/lmo1720/Self-App/FShot/tests/FShot.Platform.MacOS.Tests/MacCaptureServiceTests.fs): 4 unit tests (headless, permission denied, screen not found, error mapper).
  - [03_99_Resume_State_PM3.03.md](file:///Users/lmo1720/Self-App/FShot/docs/3.Progress/phaseMacOS/03_99_Resume_State_PM3.03.md).
- **Files hiện hữu đã sửa (đúng scope):**
  - [build-shim.sh](file:///Users/lmo1720/Self-App/FShot/src/FShot.Platform.MacOS/native/build-shim.sh): link `-framework CoreMedia -framework CoreVideo -framework ScreenCaptureKit`.
  - [fshot_macos_shim.h](file:///Users/lmo1720/Self-App/FShot/src/FShot.Platform.MacOS/native/fshot_macos_shim.h), [fshot_macos_shim.m](file:///Users/lmo1720/Self-App/FShot/src/FShot.Platform.MacOS/native/fshot_macos_shim.m): thêm enum `FSHOT_CAPTURE_*`, `FShotSingleFrameOutput` (`SCStreamOutput`, `SCStreamDelegate`), `fshot_macos_capture_display_sck` (`SCScreenshotManager.captureImage` 14+ và `SCStream` single-frame 12.3–13.x với `queueDepth = 1`, loại trừ `currentApplication`, `showsCursor = false`, `kCVPixelFormatType_32BGRA`, tái sử dụng `fshot_macos_cgimage_to_srgb_bgra`).
  - [MacNative.fs](file:///Users/lmo1720/Self-App/FShot/src/FShot.Platform.MacOS/MacNative.fs): P/Invoke `fshot_macos_capture_display_sck`, hằng số `CaptureOk` / `CaptureErr*` và wrapper `captureDisplaySck`.
  - [FShot.Platform.MacOS.fsproj](file:///Users/lmo1720/Self-App/FShot/src/FShot.Platform.MacOS/FShot.Platform.MacOS.fsproj), [MacPlatformServicesFactory.fs](file:///Users/lmo1720/Self-App/FShot/src/FShot.Platform.MacOS/MacPlatformServicesFactory.fs): nối `MacCaptureService` vào `PlatformServices.Capture`.
  - [FShot.Platform.MacOS.Tests.fsproj](file:///Users/lmo1720/Self-App/FShot/tests/FShot.Platform.MacOS.Tests/FShot.Platform.MacOS.Tests.fsproj).
  - [03_00_MacOS_Progress_Overview.md](file:///Users/lmo1720/Self-App/FShot/docs/3.Progress/phaseMacOS/03_00_MacOS_Progress_Overview.md) & [03_30_SubPhase3_Capture_Overlay_Hotkeys_Progress.md](file:///Users/lmo1720/Self-App/FShot/docs/3.Progress/phaseMacOS/03_30_SubPhase3_Capture_Overlay_Hotkeys_Progress.md).
- **Kiểm tra Zero-Regression Windows/Linux:**
  - `git diff --stat src/FShot.Platform.Win32/ src/FShot.Platform.Linux/ src/FShot.Core/ src/FShot.Rendering.Skia/ src/FShot.Platform.Abstractions/ src/FShot.Platform.Common/` → **rỗng**.

---

## Kết quả Build & Test

- `./src/FShot.Platform.MacOS/native/build-shim.sh` → **PASS** (Mach-O 64-bit `arm64`, 0 warnings).
- `/Users/lmo1720/.dotnet/dotnet test tests/FShot.Platform.MacOS.Tests/FShot.Platform.MacOS.Tests.fsproj --no-restore` → **PASS (`71 / 71` tests, `0` failed, 363 ms, 0 warnings)**.

---

## Quyết định / Lưu ý Cho Session Tiếp Theo (`PM3.04`)

- `CaptureScreenAsync` hiện dùng `ScreenCaptureKit`; `PM3.04` sẽ bổ sung fallback `CGDisplayCreateImage(displayId)` khi macOS < 12.3 hoặc `ScreenCaptureKit` lỗi khởi tạo, và nâng cấp `CaptureVirtualScreenAsync()` sang chụp song song các display active cho cùng thời điểm freeze-frame.
