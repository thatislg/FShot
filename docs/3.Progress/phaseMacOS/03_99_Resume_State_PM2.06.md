# Resume State — `PM2.06` (Sub-Phase 2: 6/9 DONE)

---

## Thông tin Session

- **Task vừa hoàn thành:** `PM2.06` — Triển khai `MacStartupService` (`SMAppService.mainApp` cho macOS 13+ `.app` qua native shim + fallback `~/Library/LaunchAgents/org.fshot.FShot.plist`).
- **Trạng thái:** `DONE` (**Sub-Phase 2: 6 / 9 — Tổng tiến độ: 11 / 29 (38%)**)
- **Task tiếp theo:** `PM2.07` — Triển khai `MacClipboardService` (`NSPasteboard` `public.png` & `public.utf8-plain-text`).
- **Tài liệu thiết kế cần đọc ở session mới:**
  - [01_03_PathsIpcStartupAndSystemServices.md](file:///Users/lmo1720/Self-App/FShot/docs/2.Design/Phase3/01_Platform_MacOS_Core/01_03_PathsIpcStartupAndSystemServices.md) (mục 4)

---

## Tóm tắt Thay đổi

- **Files mới tạo:**
  - [MacStartupService.fs](file:///Users/lmo1720/Self-App/FShot/src/FShot.Platform.MacOS/Startup/MacStartupService.fs) (`MacLaunchAgent`, `MacStartupService`: nhánh `SMAppService.mainApp` ánh xạ `requiresApproval` → `DisabledByUserInSystemSettings`, nhánh fallback LaunchAgent plist).
  - [MacStartupServiceTests.fs](file:///Users/lmo1720/Self-App/FShot/tests/FShot.Platform.MacOS.Tests/MacStartupServiceTests.fs) (test XML plist, escape `&` và giữ dấu cách, bật/tắt/xóa plist, nhánh macOS < 13, nhánh `SMAppService`).
  - [03_99_Resume_State_PM2.06.md](file:///Users/lmo1720/Self-App/FShot/docs/3.Progress/phaseMacOS/03_99_Resume_State_PM2.06.md).
- **Files hiện hữu đã sửa (đúng scope):**
  - [fshot_macos_shim.h](file:///Users/lmo1720/Self-App/FShot/src/FShot.Platform.MacOS/native/fshot_macos_shim.h), [fshot_macos_shim.m](file:///Users/lmo1720/Self-App/FShot/src/FShot.Platform.MacOS/native/fshot_macos_shim.m), [build-shim.sh](file:///Users/lmo1720/Self-App/FShot/src/FShot.Platform.MacOS/native/build-shim.sh): thêm `-framework ServiceManagement` và 3 hàm `fshot_macos_smapp_status`, `fshot_macos_smapp_register`, `fshot_macos_smapp_unregister` (gated `@available(macOS 13.0, *)`).
  - [MacNative.fs](file:///Users/lmo1720/Self-App/FShot/src/FShot.Platform.MacOS/MacNative.fs): wrapper `smAppStatus`, `smAppRegister`, `smAppUnregister`.
  - [FShot.Platform.MacOS.fsproj](file:///Users/lmo1720/Self-App/FShot/src/FShot.Platform.MacOS/FShot.Platform.MacOS.fsproj), [MacPlatformServicesFactory.fs](file:///Users/lmo1720/Self-App/FShot/src/FShot.Platform.MacOS/MacPlatformServicesFactory.fs), [FShot.Platform.MacOS.Tests.fsproj](file:///Users/lmo1720/Self-App/FShot/tests/FShot.Platform.MacOS.Tests/FShot.Platform.MacOS.Tests.fsproj).
  - [03_00_MacOS_Progress_Overview.md](file:///Users/lmo1720/Self-App/FShot/docs/3.Progress/phaseMacOS/03_00_MacOS_Progress_Overview.md) & [03_20_SubPhase2_MacOS_Core_Services_Progress.md](file:///Users/lmo1720/Self-App/FShot/docs/3.Progress/phaseMacOS/03_20_SubPhase2_MacOS_Core_Services_Progress.md).
- **Kiểm tra Zero-Regression Windows/Linux:**
  - `git diff --stat src/FShot.Platform.Win32/ src/FShot.Platform.Linux/ src/FShot.Core/ src/FShot.Rendering.Skia/ src/FShot.Platform.Abstractions/ src/FShot.Platform.Common/` → **rỗng**.

---

## Kết quả Build & Test

- `./src/FShot.Platform.MacOS/native/build-shim.sh` → **PASS** (Mach-O 64-bit `arm64`, `-framework ServiceManagement`).
- `/Users/lmo1720/.dotnet/dotnet test tests/FShot.Platform.MacOS.Tests/FShot.Platform.MacOS.Tests.fsproj --no-restore` → **PASS (`37 / 37` tests, `0` failed, 62 ms)**.
