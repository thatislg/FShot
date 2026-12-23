# Resume State — `PM2.09` (Chốt Sub-Phase 2: 9/9 DONE)

---

## Thông tin Session

- **Task vừa hoàn thành:** `PM2.09` — Triển khai `MacNotificationService` (`UNUserNotificationCenter` cho `.app` bundle + fallback `AvaloniaNotificationService`).
- **Trạng thái:** `DONE` (**Sub-Phase 2 hoàn thành 9 / 9 — 100% — Tổng tiến độ: 14 / 29 (48%)**)
- **Task tiếp theo:** `PM3.01` — Triển khai `MacScreenEnumerator` (`CGDisplayBounds` + `NSScreen` scale/name/notch + `TryGetScreenAtCursor`).
- **Tài liệu thiết kế cần đọc ở session mới:**
  - [02_01_ScreenEnumerationAndCoordinates.md](file:///Users/lmo1720/Self-App/FShot/docs/2.Design/Phase3/02_MacOS_Capture_And_Overlay/02_01_ScreenEnumerationAndCoordinates.md)
  - [03_30_SubPhase3_Capture_Overlay_Hotkeys_Progress.md](file:///Users/lmo1720/Self-App/FShot/docs/3.Progress/phaseMacOS/03_30_SubPhase3_Capture_Overlay_Hotkeys_Progress.md)

---

## Tóm tắt Thay đổi

- **Files mới tạo:**
  - [MacNotificationService.fs](file:///Users/lmo1720/Self-App/FShot/src/FShot.Platform.MacOS/Notifications/MacNotificationService.fs) (chỉ khởi tạo native khi `MacAppBundle`, click callback gọi `IFileExplorerService.RevealFile`, fallback sạch khi unpackaged hoặc lỗi/thiếu quyền).
  - [MacNotificationServiceTests.fs](file:///Users/lmo1720/Self-App/FShot/tests/FShot.Platform.MacOS.Tests/MacNotificationServiceTests.fs).
  - [03_99_Resume_State_PM2.09.md](file:///Users/lmo1720/Self-App/FShot/docs/3.Progress/phaseMacOS/03_99_Resume_State_PM2.09.md).
- **Files hiện hữu đã sửa (đúng scope):**
  - [fshot_macos_shim.h](file:///Users/lmo1720/Self-App/FShot/src/FShot.Platform.MacOS/native/fshot_macos_shim.h), [fshot_macos_shim.m](file:///Users/lmo1720/Self-App/FShot/src/FShot.Platform.MacOS/native/fshot_macos_shim.m), [build-shim.sh](file:///Users/lmo1720/Self-App/FShot/src/FShot.Platform.MacOS/native/build-shim.sh): thêm `-framework UserNotifications`, `fshot_macos_notification_init`, `fshot_macos_notification_show` và `FShotNotificationDelegate` (sử dụng `UNNotificationPresentationOptionBanner | UNNotificationPresentationOptionList | UNNotificationPresentationOptionSound`, 0 warning).
  - [MacNative.fs](file:///Users/lmo1720/Self-App/FShot/src/FShot.Platform.MacOS/MacNative.fs): wrapper `notificationInit` (pin callback tránh GC), `notificationShow`.
  - [FShot.Platform.MacOS.fsproj](file:///Users/lmo1720/Self-App/FShot/src/FShot.Platform.MacOS/FShot.Platform.MacOS.fsproj), [MacPlatformServicesFactory.fs](file:///Users/lmo1720/Self-App/FShot/src/FShot.Platform.MacOS/MacPlatformServicesFactory.fs), [FShot.Platform.MacOS.Tests.fsproj](file:///Users/lmo1720/Self-App/FShot/tests/FShot.Platform.MacOS.Tests/FShot.Platform.MacOS.Tests.fsproj).
  - [03_00_MacOS_Progress_Overview.md](file:///Users/lmo1720/Self-App/FShot/docs/3.Progress/phaseMacOS/03_00_MacOS_Progress_Overview.md) & [03_20_SubPhase2_MacOS_Core_Services_Progress.md](file:///Users/lmo1720/Self-App/FShot/docs/3.Progress/phaseMacOS/03_20_SubPhase2_MacOS_Core_Services_Progress.md).
- **Kiểm tra Zero-Regression Windows/Linux:**
  - `git diff --stat src/FShot.Platform.Win32/ src/FShot.Platform.Linux/ src/FShot.Core/ src/FShot.Rendering.Skia/ src/FShot.Platform.Abstractions/ src/FShot.Platform.Common/` → **rỗng**.

---

## Kết quả Build & Test

- `./src/FShot.Platform.MacOS/native/build-shim.sh` → **PASS** (Mach-O 64-bit `arm64`, 0 warnings, links `Foundation`, `AppKit`, `CoreGraphics`, `ServiceManagement`, `UserNotifications`).
- `/Users/lmo1720/.dotnet/dotnet test tests/FShot.Platform.MacOS.Tests/FShot.Platform.MacOS.Tests.fsproj --no-restore` → **PASS (`56 / 56` tests, `0` failed, 339 ms, 0 warnings)**.

---

## Quyết định / Lưu ý Cho Sub-Phase 3

- Toàn bộ **9 / 9 dịch vụ lõi của Sub-Phase 2** đã hoàn thành và nối trực tiếp vào `MacPlatformServicesFactory.create`.
- Session tiếp theo bắt đầu **Sub-Phase 3 (`PM3.01`)** từ [03_99_Resume_State_PM2.09.md](file:///Users/lmo1720/Self-App/FShot/docs/3.Progress/phaseMacOS/03_99_Resume_State_PM2.09.md).
