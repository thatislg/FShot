# Resume State — `PM3.05`

---

## Thông tin Session

- **Task vừa hoàn thành:** `PM3.05` — `MacOverlayWindowPositioner` (`NSScreenSaverWindowLevel`, `CanJoinAllSpaces | FullScreenAuxiliary`, quy đổi Bottom-Left).
- **Trạng thái:** `DONE` (**Sub-Phase 3: 5 / 9 — Tổng tiến độ: 19 / 29 (66%)**)
- **Task tiếp theo:** `PM3.06` — Điều phối Per-Monitor Fullscreen Overlay trên macOS & kiểm thử mixed-DPI / separate Spaces / Fullscreen apps.
- **Tài liệu thiết kế cần đọc ở session mới:**
  - [02_03_OverlaySpacesAndNotch.md](file:///Users/lmo1720/Self-App/FShot/docs/2.Design/Phase3/02_MacOS_Capture_And_Overlay/02_03_OverlaySpacesAndNotch.md) (mục 1)
  - [03_30_SubPhase3_Capture_Overlay_Hotkeys_Progress.md](file:///Users/lmo1720/Self-App/FShot/docs/3.Progress/phaseMacOS/03_30_SubPhase3_Capture_Overlay_Hotkeys_Progress.md)

---

## Tóm tắt Thay đổi

- **Files mới tạo:**
  - [MacOverlayWindowPositioner.fs](file:///Users/lmo1720/Self-App/FShot/src/FShot.Platform.MacOS/Overlay/MacOverlayWindowPositioner.fs): `MacOverlayWindowHelpers` (`isSupportedHandleDescriptor`, `computeOverlayFrame`, `shouldMakeKey`) và `MacOverlayWindowPositioner` (`IOverlayWindowPositioner`, không dùng reflection).
  - [MacOverlayWindowPositionerTests.fs](file:///Users/lmo1720/Self-App/FShot/tests/FShot.Platform.MacOS.Tests/MacOverlayWindowPositionerTests.fs): 5 unit tests (handle descriptor, Top-Left → Bottom-Left theo `PrimaryHeight`, focus cursor, bỏ qua handle 0/không hợp lệ, gọi native shim).
  - [03_99_Resume_State_PM3.05.md](file:///Users/lmo1720/Self-App/FShot/docs/3.Progress/phaseMacOS/03_99_Resume_State_PM3.05.md).
- **Files hiện hữu đã sửa (đúng scope):**
  - [fshot_macos_shim.h](file:///Users/lmo1720/Self-App/FShot/src/FShot.Platform.MacOS/native/fshot_macos_shim.h), [fshot_macos_shim.m](file:///Users/lmo1720/Self-App/FShot/src/FShot.Platform.MacOS/native/fshot_macos_shim.m): thêm `fshot_macos_configure_overlay_window` (chấp nhận `NSWindow` hoặc `NSView`, chạy trên main thread, `borderless`/`hasShadow = NO`/`opaque = NO`, `NSScreenSaverWindowLevel`, `CanJoinAllSpaces | FullScreenAuxiliary | Stationary | IgnoresCycle`, `makeKeyAndOrderFront` + `[NSApp activate]` macOS 14+ / fallback 12.3–13.x, 0 warning).
  - [MacNative.fs](file:///Users/lmo1720/Self-App/FShot/src/FShot.Platform.MacOS/MacNative.fs): P/Invoke `fshot_macos_configure_overlay_window` + wrapper `configureOverlayWindow`.
  - [FShot.Platform.MacOS.fsproj](file:///Users/lmo1720/Self-App/FShot/src/FShot.Platform.MacOS/FShot.Platform.MacOS.fsproj), [MacPlatformServicesFactory.fs](file:///Users/lmo1720/Self-App/FShot/src/FShot.Platform.MacOS/MacPlatformServicesFactory.fs): nối `MacOverlayWindowPositioner` vào `PlatformServices.OverlayPositioner`.
  - [FShot.Platform.MacOS.Tests.fsproj](file:///Users/lmo1720/Self-App/FShot/tests/FShot.Platform.MacOS.Tests/FShot.Platform.MacOS.Tests.fsproj).
  - [03_00_MacOS_Progress_Overview.md](file:///Users/lmo1720/Self-App/FShot/docs/3.Progress/phaseMacOS/03_00_MacOS_Progress_Overview.md) & [03_30_SubPhase3_Capture_Overlay_Hotkeys_Progress.md](file:///Users/lmo1720/Self-App/FShot/docs/3.Progress/phaseMacOS/03_30_SubPhase3_Capture_Overlay_Hotkeys_Progress.md).
- **Kiểm tra Zero-Regression Windows/Linux:**
  - `git diff --stat src/FShot.Platform.Win32/ src/FShot.Platform.Linux/ src/FShot.Core/ src/FShot.Rendering.Skia/ src/FShot.Platform.Abstractions/ src/FShot.Platform.Common/` → **rỗng**.

---

## Kết quả Build & Test

- `./src/FShot.Platform.MacOS/native/build-shim.sh` → **PASS** (Mach-O 64-bit `arm64`, 0 warnings).
- `/Users/lmo1720/.dotnet/dotnet test tests/FShot.Platform.MacOS.Tests/FShot.Platform.MacOS.Tests.fsproj --no-restore` → **PASS (`79 / 79` tests, `0` failed, 403 ms, 0 warnings)**.

---

## Quyết định / Lưu ý Cho Session Tiếp Theo (`PM3.06`)

- `MacOverlayWindowPositioner` tự động chọn cửa sổ dưới con trỏ chuột để gọi `makeKeyAndOrderFront` (bấm `Esc`/`Enter`/`Cmd+C` ăn ngay).
- `PM3.06` cần kiểm tra cách `FShot.UI` sử dụng `Capabilities.SupportsVirtualDesktopOverlay` / Per-Monitor Fullscreen Coordinator trên macOS để đảm bảo khi `HasSeparateSpaces = true`, mở N cửa sổ fullscreen đúng từng màn hình với `CaptureResult` theo `backingScaleFactor` riêng.
