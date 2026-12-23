# Resume State — `PM3.02`

---

## Thông tin Session

- **Task vừa hoàn thành:** `PM3.02` — Bộ chuẩn hóa Pixel & Color Space (`Display P3` → `sRGB`, `BGRA8888`).
- **Trạng thái:** `DONE` (**Sub-Phase 3: 2 / 9 — Tổng tiến độ: 16 / 29 (55%)**)
- **Task tiếp theo:** `PM3.03` — `MacCaptureService` nhánh `ScreenCaptureKit` (`SCScreenshotManager` 14+ & `SCStream` 12.3–13.x).
- **Tài liệu thiết kế cần đọc ở session mới:**
  - [02_02_ScreenCaptureAndColorSpace.md](file:///Users/lmo1720/Self-App/FShot/docs/2.Design/Phase3/02_MacOS_Capture_And_Overlay/02_02_ScreenCaptureAndColorSpace.md) (mục 1–2)
  - [03_30_SubPhase3_Capture_Overlay_Hotkeys_Progress.md](file:///Users/lmo1720/Self-App/FShot/docs/3.Progress/phaseMacOS/03_30_SubPhase3_Capture_Overlay_Hotkeys_Progress.md)

---

## Tóm tắt Thay đổi

- **Files mới tạo:**
  - [MacColorSpaceConverter.fs](file:///Users/lmo1720/Self-App/FShot/src/FShot.Platform.MacOS/Capture/MacColorSpaceConverter.fs): `MacColorSpace` (`SRgb | DisplayP3`), `NormalizedBgraImage` và `convertToSrgbBgra`.
  - [MacColorSpaceConverterTests.fs](file:///Users/lmo1720/Self-App/FShot/tests/FShot.Platform.MacOS.Tests/MacColorSpaceConverterTests.fs): 3 unit/native tests kiểm chứng màu sRGB thuần giữ nguyên `BGRA8888` + `A = 0xFF`, `Display P3` color-match sang `sRGB`, và validate đầu vào không throw.
  - [03_99_Resume_State_PM3.02.md](file:///Users/lmo1720/Self-App/FShot/docs/3.Progress/phaseMacOS/03_99_Resume_State_PM3.02.md).
- **Files hiện hữu đã sửa (đúng scope):**
  - [fshot_macos_shim.h](file:///Users/lmo1720/Self-App/FShot/src/FShot.Platform.MacOS/native/fshot_macos_shim.h), [fshot_macos_shim.m](file:///Users/lmo1720/Self-App/FShot/src/FShot.Platform.MacOS/native/fshot_macos_shim.m): thêm helper nội bộ `fshot_macos_cgimage_to_srgb_bgra` (sẽ dùng trực tiếp ở `PM3.03`/`PM3.04`) và C ABI `fshot_macos_convert_bgra_to_srgb` (`kCGColorSpaceSRGB`, `kCGImageAlphaPremultipliedFirst | kCGBitmapByteOrder32Little`, `kCGBlendModeCopy`, giải phóng chặt `CGContext`/`CGColorSpace`/`CGImage`/`CGDataProvider`).
  - [MacNative.fs](file:///Users/lmo1720/Self-App/FShot/src/FShot.Platform.MacOS/MacNative.fs): P/Invoke `fshot_macos_convert_bgra_to_srgb` + wrapper `convertBgraToSrgb`.
  - [FShot.Platform.MacOS.fsproj](file:///Users/lmo1720/Self-App/FShot/src/FShot.Platform.MacOS/FShot.Platform.MacOS.fsproj), [FShot.Platform.MacOS.Tests.fsproj](file:///Users/lmo1720/Self-App/FShot/tests/FShot.Platform.MacOS.Tests/FShot.Platform.MacOS.Tests.fsproj).
  - [03_00_MacOS_Progress_Overview.md](file:///Users/lmo1720/Self-App/FShot/docs/3.Progress/phaseMacOS/03_00_MacOS_Progress_Overview.md) & [03_30_SubPhase3_Capture_Overlay_Hotkeys_Progress.md](file:///Users/lmo1720/Self-App/FShot/docs/3.Progress/phaseMacOS/03_30_SubPhase3_Capture_Overlay_Hotkeys_Progress.md).
- **Kiểm tra Zero-Regression Windows/Linux:**
  - `git diff --stat src/FShot.Platform.Win32/ src/FShot.Platform.Linux/ src/FShot.Core/ src/FShot.Rendering.Skia/ src/FShot.Platform.Abstractions/ src/FShot.Platform.Common/` → **rỗng**.

---

## Kết quả Build & Test

- `./src/FShot.Platform.MacOS/native/build-shim.sh` → **PASS** (Mach-O 64-bit `arm64`, 0 warnings).
- `/Users/lmo1720/.dotnet/dotnet test tests/FShot.Platform.MacOS.Tests/FShot.Platform.MacOS.Tests.fsproj --no-restore` → **PASS (`67 / 67` tests, `0` failed, 403 ms, 0 warnings)**.

---

## Quyết định / Lưu ý Cho Session Tiếp Theo (`PM3.03`)

- Helper `fshot_macos_cgimage_to_srgb_bgra` đã sẵn sàng trong [fshot_macos_shim.m](file:///Users/lmo1720/Self-App/FShot/src/FShot.Platform.MacOS/native/fshot_macos_shim.m) để dùng thẳng cho kết quả `SCScreenshotManager.captureImage` (macOS 14+), `SCStream` single-frame (macOS 12.3–13.x), và fallback `CGDisplayCreateImage` (`PM3.04`).
- Nhớ bổ sung `-framework ScreenCaptureKit -framework CoreMedia -framework CoreVideo` vào [build-shim.sh](file:///Users/lmo1720/Self-App/FShot/src/FShot.Platform.MacOS/native/build-shim.sh) khi triển khai `PM3.03`.
