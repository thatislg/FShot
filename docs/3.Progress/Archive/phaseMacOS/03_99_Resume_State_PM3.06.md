# Resume State — `PM3.06`

---

## Thông tin Session

- **Task vừa hoàn thành:** `PM3.06` — Điều phối Per-Monitor Fullscreen Overlay trên macOS (`MacOverlayCoordinator` + `MacOverlayPlanner` + `MacOverlaySession`).
- **Trạng thái:** `DONE` (**Sub-Phase 3: 6 / 9 — Tổng tiến độ: 20 / 29 (69%)**)
- **Task tiếp theo:** `PM3.07` — Xử lý vùng khuyết camera (Notch, `safeAreaInsets.top`) & Auto-Hide Menu Bar/Dock.
- **Tài liệu thiết kế cần đọc ở session mới:**
  - [02_03_OverlaySpacesAndNotch.md](file:///Users/lmo1720/Self-App/FShot/docs/2.Design/Phase3/02_MacOS_Capture_And_Overlay/02_03_OverlaySpacesAndNotch.md) (mục 3–4)
  - [03_30_SubPhase3_Capture_Overlay_Hotkeys_Progress.md](file:///Users/lmo1720/Self-App/FShot/docs/3.Progress/phaseMacOS/03_30_SubPhase3_Capture_Overlay_Hotkeys_Progress.md)

---

## Tóm tắt Thay đổi

- **Files mới tạo:**
  - [MacOverlayCoordinator.fs](file:///Users/lmo1720/Self-App/FShot/src/FShot.Platform.MacOS/Overlay/MacOverlayCoordinator.fs): `MacOverlayMode` (`PerMonitorFullscreen | SingleVirtualDesktop`), `MacOverlayWindowPlan`, `MacOverlayPreparedWindow`, `MacOverlaySession` (đóng đồng loạt idempotent), `MacOverlayPlanner` và `MacOverlayCoordinator` (chụp song song per-monitor bằng `Async.Parallel` và gọi `IOverlayWindowPositioner.ApplyVirtualBounds`).
  - [MacOverlayCoordinatorTests.fs](file:///Users/lmo1720/Self-App/FShot/tests/FShot.Platform.MacOS.Tests/MacOverlayCoordinatorTests.fs): 4 unit tests (PerMonitorFullscreen với cursor focus, fallback focus màn chính, SingleVirtualDesktop khi `spans-displays = true`, `MacOverlaySession.CloseAll()` idempotent).
  - [03_99_Resume_State_PM3.06.md](file:///Users/lmo1720/Self-App/FShot/docs/3.Progress/phaseMacOS/03_99_Resume_State_PM3.06.md).
- **Files hiện hữu đã sửa (đúng scope):**
  - [FShot.Platform.MacOS.fsproj](file:///Users/lmo1720/Self-App/FShot/src/FShot.Platform.MacOS/FShot.Platform.MacOS.fsproj), [FShot.Platform.MacOS.Tests.fsproj](file:///Users/lmo1720/Self-App/FShot/tests/FShot.Platform.MacOS.Tests/FShot.Platform.MacOS.Tests.fsproj).
  - [03_00_MacOS_Progress_Overview.md](file:///Users/lmo1720/Self-App/FShot/docs/3.Progress/phaseMacOS/03_00_MacOS_Progress_Overview.md) & [03_30_SubPhase3_Capture_Overlay_Hotkeys_Progress.md](file:///Users/lmo1720/Self-App/FShot/docs/3.Progress/phaseMacOS/03_30_SubPhase3_Capture_Overlay_Hotkeys_Progress.md).
- **Xác nhận tích hợp `FShot.UI`:**
  - `src/FShot.UI/Windows/CaptureOverlayWindow.axaml.fs:159` đã gọi trực tiếp `PlatformRuntime.current().OverlayPositioner.ApplyVirtualBounds(handle.Handle, handle.HandleDescriptor, bounds, physicalBounds)`.
- **Kiểm tra Zero-Regression Windows/Linux:**
  - `git diff --stat src/FShot.Platform.Win32/ src/FShot.Platform.Linux/ src/FShot.Core/ src/FShot.Rendering.Skia/ src/FShot.Platform.Abstractions/ src/FShot.Platform.Common/` → **rỗng**.

---

## Kết quả Build & Test

- `/Users/lmo1720/.dotnet/dotnet test tests/FShot.Platform.MacOS.Tests/FShot.Platform.MacOS.Tests.fsproj --no-restore` → **PASS (`83 / 83` tests, `0` failed, 112 ms, 0 warnings)**.

---

## Quyết định / Lưu ý Cho Session Tiếp Theo (`PM3.07`)

- `MacOverlayWindowPlan.SafeAreaInsetTop` đã mang sẵn chiều cao notch theo từng màn hình để `PM3.07` xây dựng helper né vùng khuyết camera (notch) cho toolbar/hint nổi.
