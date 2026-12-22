# Resume State — `PM2.01` (Sub-Phase 2: 1/9 DONE)

---

## Thông tin Session

- **Task vừa hoàn thành:** `PM2.01` — Triển khai `MacEnvironmentDetector` (phiên bản macOS, arch, `.app`/sandbox, `HasSeparateSpaces`, `DisplayServer`) và `PlatformCapabilities`.
- **Trạng thái:** `DONE` (**Sub-Phase 2: 1 / 9 — Tổng tiến độ: 6 / 29 (21%)**)
- **Task tiếp theo:** `PM2.02` — Triển khai `MacTccPermissionHelper` (Screen Recording, Accessibility, deep link System Settings, macOS 15+ check).
- **Tài liệu thiết kế cần đọc ở session mới:**
  - [01_02_TccPermissionsAndEnvironment.md](file:///Users/lmo1720/Self-App/FShot/docs/2.Design/Phase3/01_Platform_MacOS_Core/01_02_TccPermissionsAndEnvironment.md) (mục 2)
  - [03_20_SubPhase2_MacOS_Core_Services_Progress.md](file:///Users/lmo1720/Self-App/FShot/docs/3.Progress/phaseMacOS/03_20_SubPhase2_MacOS_Core_Services_Progress.md)

---

## Tóm tắt Thay đổi

- **Files mới tạo:**
  - [MacEnvironmentDetector.fs](file:///Users/lmo1720/Self-App/FShot/src/FShot.Platform.MacOS/Environment/MacEnvironmentDetector.fs) (`MacEnvironmentInfo`, `isAppBundlePath`, `isSandboxedFromEnv`, `resolveHasSeparateSpaces`, `resolveDisplayServer`, `toPlatformCapabilities`, `detectWith`, `detect`, `detectCapabilities`).
  - [MacEnvironmentDetectorTests.fs](file:///Users/lmo1720/Self-App/FShot/tests/FShot.Platform.MacOS.Tests/MacEnvironmentDetectorTests.fs) (unit test cho mọi nhánh phát hiện môi trường & smoke test trên host macOS).
  - [03_99_Resume_State_PM2.01.md](file:///Users/lmo1720/Self-App/FShot/docs/3.Progress/phaseMacOS/03_99_Resume_State_PM2.01.md).
- **Files hiện hữu đã sửa (đúng scope):**
  - [fshot_macos_shim.h](file:///Users/lmo1720/Self-App/FShot/src/FShot.Platform.MacOS/native/fshot_macos_shim.h) & [fshot_macos_shim.m](file:///Users/lmo1720/Self-App/FShot/src/FShot.Platform.MacOS/native/fshot_macos_shim.m): thêm `fshot_macos_has_separate_spaces()` (`NSUserDefaults` domain `com.apple.spaces` / `spans-displays`) và `fshot_macos_has_gui_session()` (`CGSessionCopyCurrentDictionary`).
  - [build-shim.sh](file:///Users/lmo1720/Self-App/FShot/src/FShot.Platform.MacOS/native/build-shim.sh): thêm `-framework CoreGraphics`.
  - [MacNative.fs](file:///Users/lmo1720/Self-App/FShot/src/FShot.Platform.MacOS/MacNative.fs): bổ sung wrapper `hasSeparateSpaces ()` và `hasGuiSession ()`.
  - [FShot.Platform.MacOS.fsproj](file:///Users/lmo1720/Self-App/FShot/src/FShot.Platform.MacOS/FShot.Platform.MacOS.fsproj): thêm `Compile Environment\MacEnvironmentDetector.fs`.
  - [MacPlatformServicesFactory.fs](file:///Users/lmo1720/Self-App/FShot/src/FShot.Platform.MacOS/MacPlatformServicesFactory.fs): nối `Capabilities = MacEnvironmentDetector.detectCapabilities ()`.
  - [FShot.Platform.MacOS.Tests.fsproj](file:///Users/lmo1720/Self-App/FShot/tests/FShot.Platform.MacOS.Tests/FShot.Platform.MacOS.Tests.fsproj): thêm `Compile MacEnvironmentDetectorTests.fs`.
  - [MacPlatformBootstrapTests.fs](file:///Users/lmo1720/Self-App/FShot/tests/FShot.Platform.MacOS.Tests/MacPlatformBootstrapTests.fs): cập nhật assertion capability khớp với `MacEnvironmentDetector.detect ()`.
  - [03_00_MacOS_Progress_Overview.md](file:///Users/lmo1720/Self-App/FShot/docs/3.Progress/phaseMacOS/03_00_MacOS_Progress_Overview.md) & [03_20_SubPhase2_MacOS_Core_Services_Progress.md](file:///Users/lmo1720/Self-App/FShot/docs/3.Progress/phaseMacOS/03_20_SubPhase2_MacOS_Core_Services_Progress.md).
- **Kiểm tra Zero-Regression Windows/Linux:**
  - `git diff --stat src/FShot.Platform.Win32/ src/FShot.Platform.Linux/ src/FShot.Core/ src/FShot.Rendering.Skia/ src/FShot.Platform.Abstractions/ src/FShot.Platform.Common/` → **rỗng**.

---

## Kết quả Build & Test

- `./src/FShot.Platform.MacOS/native/build-shim.sh` → **PASS** (Mach-O 64-bit `arm64`, `-framework Foundation -framework CoreGraphics`).
- `/Users/lmo1720/.dotnet/dotnet test tests/FShot.Platform.MacOS.Tests/FShot.Platform.MacOS.Tests.fsproj --no-restore` → **PASS (`16 / 16` tests, `0` failed, 257 ms)**.

---

## Vấn đề Còn Tồn / Quyết định Cần Nhớ Cho Session Sau

- `.NET SDK 8.0.425` (`osx-arm64`) nằm tại `/Users/lmo1720/.dotnet/dotnet`.
- Lưu ý trong `MacEnvironmentDetector.fs`: `fshot_macos_shim.m` đã link sẵn `CoreGraphics`; `PM2.02` có thể tái sử dụng hoặc thêm `ApplicationServices` cho `AXIsProcessTrusted`.
- Task tiếp theo là `PM2.02` (`MacTccPermissionHelper`).
