# Resume State — `PM3.07`

---

## Thông tin Session

- **Task vừa hoàn thành:** `PM3.07` — Xử lý vùng khuyết camera (Notch, `safeAreaInsets.top`) & Auto-Hide Menu Bar/Dock.
- **Trạng thái:** `DONE` (**Sub-Phase 3: 7 / 9 — Tổng tiến độ: 21 / 29 (72%)**)
- **Task tiếp theo:** `PM3.08` — `MacGlobalHotkeyService` (Carbon `RegisterEventHotKey`, bảng `kVK_*`, default tránh `Cmd+Shift+3/4/5`, skip-rebind).
- **Tài liệu thiết kế cần đọc ở session mới:**
  - [03_01_GlobalHotkeysStrategy.md](file:///Users/lmo1720/Self-App/FShot/docs/2.Design/Phase3/03_MacOS_Hotkeys_And_UI_Adaptation/03_01_GlobalHotkeysStrategy.md)
  - [03_30_SubPhase3_Capture_Overlay_Hotkeys_Progress.md](file:///Users/lmo1720/Self-App/FShot/docs/3.Progress/phaseMacOS/03_30_SubPhase3_Capture_Overlay_Hotkeys_Progress.md)

---

## Tóm tắt Thay đổi

- **Files mới tạo:**
  - [MacNotchLayoutHelper.fs](file:///Users/lmo1720/Self-App/FShot/src/FShot.Platform.MacOS/Overlay/MacNotchLayoutHelper.fs): `getSafeAreaTop`, `getSafeOverlayContentBounds`, `clampFloatingUiTop`, `clampFloatingUiRect`, `getNotchHeightForScreen`.
  - [MacNotchLayoutHelperTests.fs](file:///Users/lmo1720/Self-App/FShot/tests/FShot.Platform.MacOS.Tests/MacNotchLayoutHelperTests.fs): 4 unit tests (safe bounds trừ notch, clamp top, clamp rect trong màn hình và dưới notch, xử lý notch âm).
  - [03_99_Resume_State_PM3.07.md](file:///Users/lmo1720/Self-App/FShot/docs/3.Progress/phaseMacOS/03_99_Resume_State_PM3.07.md).
- **Files hiện hữu đã sửa (đúng scope):**
  - [FShot.Platform.MacOS.fsproj](file:///Users/lmo1720/Self-App/FShot/src/FShot.Platform.MacOS/FShot.Platform.MacOS.fsproj), [FShot.Platform.MacOS.Tests.fsproj](file:///Users/lmo1720/Self-App/FShot/tests/FShot.Platform.MacOS.Tests/FShot.Platform.MacOS.Tests.fsproj).
  - [03_00_MacOS_Progress_Overview.md](file:///Users/lmo1720/Self-App/FShot/docs/3.Progress/phaseMacOS/03_00_MacOS_Progress_Overview.md) & [03_30_SubPhase3_Capture_Overlay_Hotkeys_Progress.md](file:///Users/lmo1720/Self-App/FShot/docs/3.Progress/phaseMacOS/03_30_SubPhase3_Capture_Overlay_Hotkeys_Progress.md).
- **Kiểm tra Zero-Regression Windows/Linux:**
  - `git diff --stat src/FShot.Platform.Win32/ src/FShot.Platform.Linux/ src/FShot.Core/ src/FShot.Rendering.Skia/ src/FShot.Platform.Abstractions/ src/FShot.Platform.Common/` → **rỗng**.

---

## Kết quả Build & Test

- `/Users/lmo1720/.dotnet/dotnet test tests/FShot.Platform.MacOS.Tests/FShot.Platform.MacOS.Tests.fsproj --no-restore` → **PASS (`87 / 87` tests, `0` failed, 107 ms, 0 warnings)**.

---

## Quyết định / Lưu ý Cho Session Tiếp Theo (`PM3.08`)

- Toàn bộ tầng **Capture & Overlay (`PM3.01`–`PM3.07`)** đã hoàn thành!
- Session tiếp theo triển khai `MacGlobalHotkeyService` (Carbon `RegisterEventHotKey`) với `-framework Carbon` trong [build-shim.sh](file:///Users/lmo1720/Self-App/FShot/src/FShot.Platform.MacOS/native/build-shim.sh).
