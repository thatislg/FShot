# Resume State — `PM3.08`

---

## Thông tin Session

- **Task vừa hoàn thành:** `PM3.08` — `MacGlobalHotkeyService` (Carbon `RegisterEventHotKey`, bảng `kVK_*`, default `Cmd+Shift+X`, skip-rebind).
- **Trạng thái:** `DONE` (**Sub-Phase 3: 8 / 9 — Tổng tiến độ: 22 / 29 (76%)**)
- **Task tiếp theo:** `PM3.09` — Tinh chỉnh UX macOS cô lập (template icon menu bar, `LSUIElement`, nhãn `Cmd`, font `vi`/`ja`).
- **Tài liệu thiết kế cần đọc ở session mới:**
  - [03_02_MinimalUiAndBuildIntegration.md](file:///Users/lmo1720/Self-App/FShot/docs/2.Design/Phase3/03_MacOS_Hotkeys_And_UI_Adaptation/03_02_MinimalUiAndBuildIntegration.md) (mục 3)
  - [03_30_SubPhase3_Capture_Overlay_Hotkeys_Progress.md](file:///Users/lmo1720/Self-App/FShot/docs/3.Progress/phaseMacOS/03_30_SubPhase3_Capture_Overlay_Hotkeys_Progress.md)

---

## Tóm tắt Thay đổi

- **Files mới tạo:**
  - [MacGlobalHotkeyService.fs](file:///Users/lmo1720/Self-App/FShot/src/FShot.Platform.MacOS/Hotkeys/MacGlobalHotkeyService.fs): `MacHotkeyMapping` (`DefaultMacCaptureGuiHotkey = "Cmd+Shift+X"`, `toCarbonModifiers`, `tryToCarbonKeyCode` tường minh cho `A..Z`, `0..9`, `F1..F20`, navigation keys, `PrintScreen`, `formatBinding`, `bindingsEqual`) và `MacGlobalHotkeyService` (`IGlobalHotkeyService`, skip-if-unchanged, `PartiallyRegistered` cho `PrintScreen`/lỗi OS, dọn sạch khi `Stop()`/`Dispose()`).
  - [MacGlobalHotkeyServiceTests.fs](file:///Users/lmo1720/Self-App/FShot/tests/FShot.Platform.MacOS.Tests/MacGlobalHotkeyServiceTests.fs): 4 unit tests (modifiers, non-contiguous `kVK_*`, `PartiallyRegistered` cho `PrintScreen` + trigger callback, skip-if-unchanged + rebind + stop).
  - [03_99_Resume_State_PM3.08.md](file:///Users/lmo1720/Self-App/FShot/docs/3.Progress/phaseMacOS/03_99_Resume_State_PM3.08.md).
- **Files hiện hữu đã sửa (đúng scope):**
  - [build-shim.sh](file:///Users/lmo1720/Self-App/FShot/src/FShot.Platform.MacOS/native/build-shim.sh): link thêm `-framework Carbon`.
  - [fshot_macos_shim.h](file:///Users/lmo1720/Self-App/FShot/src/FShot.Platform.MacOS/native/fshot_macos_shim.h), [fshot_macos_shim.m](file:///Users/lmo1720/Self-App/FShot/src/FShot.Platform.MacOS/native/fshot_macos_shim.m): thêm `fshot_macos_hotkey_install`, `fshot_macos_hotkey_register`, `fshot_macos_hotkey_unregister`, `fshot_macos_hotkey_uninstall` (signature `'FSHt'`, không cần quyền Accessibility, 0 warning).
  - [MacNative.fs](file:///Users/lmo1720/Self-App/FShot/src/FShot.Platform.MacOS/MacNative.fs): pin `HotkeyCallback` tránh GC và wrapper `hotkeyInstall`, `hotkeyRegister`, `hotkeyUnregister`, `hotkeyUninstall`.
  - [FShot.Platform.MacOS.fsproj](file:///Users/lmo1720/Self-App/FShot/src/FShot.Platform.MacOS/FShot.Platform.MacOS.fsproj), [MacPlatformServicesFactory.fs](file:///Users/lmo1720/Self-App/FShot/src/FShot.Platform.MacOS/MacPlatformServicesFactory.fs): nối `MacGlobalHotkeyService` vào `PlatformServices.Hotkeys`.
  - [FShot.Platform.MacOS.Tests.fsproj](file:///Users/lmo1720/Self-App/FShot/tests/FShot.Platform.MacOS.Tests/FShot.Platform.MacOS.Tests.fsproj).
  - [03_00_MacOS_Progress_Overview.md](file:///Users/lmo1720/Self-App/FShot/docs/3.Progress/phaseMacOS/03_00_MacOS_Progress_Overview.md) & [03_30_SubPhase3_Capture_Overlay_Hotkeys_Progress.md](file:///Users/lmo1720/Self-App/FShot/docs/3.Progress/phaseMacOS/03_30_SubPhase3_Capture_Overlay_Hotkeys_Progress.md).
- **Kiểm tra Zero-Regression Windows/Linux:**
  - `git diff --stat src/FShot.Platform.Win32/ src/FShot.Platform.Linux/ src/FShot.Core/ src/FShot.Rendering.Skia/ src/FShot.Platform.Abstractions/ src/FShot.Platform.Common/` → **rỗng**.

---

## Kết quả Build & Test

- `./src/FShot.Platform.MacOS/native/build-shim.sh` → **PASS** (Mach-O 64-bit `arm64`, 0 warnings).
- `/Users/lmo1720/.dotnet/dotnet test tests/FShot.Platform.MacOS.Tests/FShot.Platform.MacOS.Tests.fsproj --no-restore` → **PASS (`91 / 91` tests, `0` failed, 406 ms, 0 warnings)**.

---

## Quyết định / Lưu ý Cho Session Tiếp Theo (`PM3.09`)

- Còn đúng **1 task cuối cùng** để chốt Sub-Phase 3 (`PM3.09` — UX macOS cô lập).
