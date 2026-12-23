# Resume State — `PM2.02` (Sub-Phase 2: 2/9 DONE)

---

## Thông tin Session

- **Task vừa hoàn thành:** `PM2.02` — Triển khai `MacTccPermissionHelper` (Screen Recording, Accessibility, deep link System Settings, macOS 15+ check).
- **Trạng thái:** `DONE` (**Sub-Phase 2: 2 / 9 — Tổng tiến độ: 7 / 29 (24%)**)
- **Task tiếp theo:** `PM2.03` — Triển khai `MacPlatformPaths` (`~/Library/...`, `~/Pictures`, `flameshot.ini`).
- **Tài liệu thiết kế cần đọc ở session mới:**
  - [01_03_PathsIpcStartupAndSystemServices.md](file:///Users/lmo1720/Self-App/FShot/docs/2.Design/Phase3/01_Platform_MacOS_Core/01_03_PathsIpcStartupAndSystemServices.md) (mục 1.1)
  - [01_03_SystemIntegrationContracts.md](file:///Users/lmo1720/Self-App/FShot/docs/2.Design/Phase2/01_Platform_Abstractions/01_03_SystemIntegrationContracts.md) (mục 1.1)

---

## Tóm tắt Thay đổi

- **Files mới tạo:**
  - [MacTccPermissionHelper.fs](file:///Users/lmo1720/Self-App/FShot/src/FShot.Platform.MacOS/Environment/MacTccPermissionHelper.fs) (`ScreenCapturePermissionStatus`, `MacTccPermissionGate`, P/Invoke `CGPreflightScreenCaptureAccess`, `CGRequestScreenCaptureAccess`, `AXIsProcessTrusted`, deep links `Privacy_ScreenCapture` & `Privacy_Accessibility`).
  - [MacTccPermissionHelperTests.fs](file:///Users/lmo1720/Self-App/FShot/tests/FShot.Platform.MacOS.Tests/MacTccPermissionHelperTests.fs) (test one-shot request guard, không cache vĩnh viễn `true`, deep links, và live P/Invoke preflight).
  - [03_99_Resume_State_PM2.02.md](file:///Users/lmo1720/Self-App/FShot/docs/3.Progress/phaseMacOS/03_99_Resume_State_PM2.02.md).
- **Files hiện hữu đã sửa (đúng scope):**
  - [FShot.Platform.MacOS.fsproj](file:///Users/lmo1720/Self-App/FShot/src/FShot.Platform.MacOS/FShot.Platform.MacOS.fsproj): thêm `Compile Environment\MacTccPermissionHelper.fs`.
  - [FShot.Platform.MacOS.Tests.fsproj](file:///Users/lmo1720/Self-App/FShot/tests/FShot.Platform.MacOS.Tests/FShot.Platform.MacOS.Tests.fsproj): thêm `Compile MacTccPermissionHelperTests.fs`.
  - [03_00_MacOS_Progress_Overview.md](file:///Users/lmo1720/Self-App/FShot/docs/3.Progress/phaseMacOS/03_00_MacOS_Progress_Overview.md) & [03_20_SubPhase2_MacOS_Core_Services_Progress.md](file:///Users/lmo1720/Self-App/FShot/docs/3.Progress/phaseMacOS/03_20_SubPhase2_MacOS_Core_Services_Progress.md).
- **Kiểm tra Zero-Regression Windows/Linux:**
  - `git diff --stat src/FShot.Platform.Win32/ src/FShot.Platform.Linux/ src/FShot.Core/ src/FShot.Rendering.Skia/ src/FShot.Platform.Abstractions/ src/FShot.Platform.Common/` → **rỗng**.

---

## Kết quả Build & Test

- `/Users/lmo1720/.dotnet/dotnet test tests/FShot.Platform.MacOS.Tests/FShot.Platform.MacOS.Tests.fsproj --no-restore` → **PASS (`21 / 21` tests, `0` failed, 27 ms)**.

---

## Ghi chú

- `MacTccPermissionHelper` **không** gọi `CGRequestScreenCaptureAccess()` trong automated test để tránh bật popup hệ thống.
- `MacTccPermissionGate` dùng `Interlocked.CompareExchange` đảm bảo thread-safe one-shot prompt guard và luôn gọi lại `preflight ()` mỗi lần kiểm tra.
