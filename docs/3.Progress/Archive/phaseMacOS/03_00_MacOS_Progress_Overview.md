# F-Shot macOS — Master Progress Tracking

- **Cập nhật gần nhất:** 2026-12-22
- **Tiến độ tổng quan:** `[ 28 / 29 ] Tasks thực thi hoàn thành (97%)` — *(**Sub-Phase 1: 5/5 (100%)**, **Sub-Phase 2: 9/9 (100%)**, **Sub-Phase 3: 9/9 (100%)**, **Sub-Phase 4: 5/6 (83%)** trên macOS `arm64` với `.NET SDK 8.0.425`)*
- **Mục tiêu hiện tại:** **`PM4.06` đang chốt nghiệm thu thủ công** — toàn bộ kiểm tra tự động Zero-Regression & TCC capture cơ bản đã PASS; còn các mục QA phần cứng thực tế trên macOS (xem `03_99_Resume_State_PM4.06.md`).
- **Nguyên tắc session:** Mỗi task `PMx.yy` được chia nhỏ để **hoàn thành gọn trong 1 session** (có rõ tài liệu thiết kế liên kết, phạm vi file được phép sửa, tiêu chí nghiệm thu và bước bàn giao session tiếp theo).

> **Cam kết Zero-Regression bắt buộc ở mọi task:**  
> macOS là nền tảng triển khai sau cùng — **không sửa đổi** `src/FShot.Core/`, `src/FShot.Rendering.Skia/`, `src/FShot.Platform.Abstractions/`, `src/FShot.Platform.Common/`, `src/FShot.Platform.Win32/`, `src/FShot.Platform.Linux/`, `FShot.Packaging/` và `packaging/linux/`. Chỉ kế thừa.

---

## 1. Tóm tắt Trạng thái các Sub-Phase (Phase macOS)

| Sub-Phase | Mục tiêu trọng tâm | Trạng thái | Hoàn thành | File Checklist Chi tiết |
| :--- | :--- | :---: | :---: | :--- |
| **Chuẩn bị: Investigation & Design** | Nghiên cứu kỹ thuật, ràng buộc kế thừa, 4 cụm thiết kế (10 file) | **DONE** | **10 / 10 (100%)** | [2.Design/Phase3](file:///Users/lmo1720/Self-App/FShot/docs/2.Design/Phase3) |
| **Sub-Phase 1: Foundation, Build & Native Shim PoC** | Khung `FShot.Platform.MacOS`, `FShot.MacOS.slnf`, điểm nối tối thiểu `FShot.UI`, khung `libfshot_macos.dylib`, test project | **DONE** | **5 / 5 (100%)** | [03_10_SubPhase1_Foundation_And_Build_Progress.md](file:///Users/lmo1720/Self-App/FShot/docs/3.Progress/phaseMacOS/03_10_SubPhase1_Foundation_And_Build_Progress.md) |
| **Sub-Phase 2: macOS Core Services** | Env Detector, TCC, Paths, PackageInfo, Unix Socket IPC, Startup, Clipboard, Finder, Notifications | **DONE** | **9 / 9 (100%)** | [03_20_SubPhase2_MacOS_Core_Services_Progress.md](file:///Users/lmo1720/Self-App/FShot/docs/3.Progress/phaseMacOS/03_20_SubPhase2_MacOS_Core_Services_Progress.md) |
| **Sub-Phase 3: Capture, Overlay, Hotkeys & UX** | Screen/DPI, `ScreenCaptureKit`, `Display P3 → sRGB`, Fallback, Overlay Spaces/Notch, Carbon Hotkeys, Tray/Font UX | **DONE** | **9 / 9 (100%)** | [03_30_SubPhase3_Capture_Overlay_Hotkeys_Progress.md](file:///Users/lmo1720/Self-App/FShot/docs/3.Progress/phaseMacOS/03_30_SubPhase3_Capture_Overlay_Hotkeys_Progress.md) |
| **Sub-Phase 4: Packaging, Signing, CI & QA** | `Info.plist`/`.icns`/entitlements, `.app`, `.dmg`, signing & notarization, GitHub Actions `macos-latest`, QA | **IN PROGRESS** | 5 / 6 | [03_40_SubPhase4_Packaging_Signing_CI_Progress.md](file:///Users/lmo1720/Self-App/FShot/docs/3.Progress/phaseMacOS/03_40_SubPhase4_Packaging_Signing_CI_Progress.md) |

> **Mẫu bàn giao giữa các session:** Sau mỗi task, cập nhật ngắn gọn theo [03_01_Resume_State_Template.md](file:///Users/lmo1720/Self-App/FShot/docs/3.Progress/phaseMacOS/03_01_Resume_State_Template.md) để session mới nắm ngay trạng thái mà không phải đọc lại lịch sử cũ.

---

## 2. Bản đồ Truy vết Thiết kế ↔ Thực thi (Design-to-Progress Traceability Matrix)

| Cụm Thiết kế (`docs/2.Design/Phase3`) | Tài liệu Thiết kế Cụ thể | Tasks Thực thi Tương ứng |
| :--- | :--- | :--- |
| **Điều tra gốc** | [001_MacOS_Platform_Investigation.md](file:///Users/lmo1720/Self-App/FShot/docs/1.Investigation/Phase3/001_MacOS_Platform_Investigation.md) | Toàn bộ `PM1.01` → `PM4.06` |
| **01. Platform macOS Core** | [01_01_OverviewAndInheritancePolicy.md](file:///Users/lmo1720/Self-App/FShot/docs/2.Design/Phase3/01_Platform_MacOS_Core/01_01_OverviewAndInheritancePolicy.md)<br>[01_02_TccPermissionsAndEnvironment.md](file:///Users/lmo1720/Self-App/FShot/docs/2.Design/Phase3/01_Platform_MacOS_Core/01_02_TccPermissionsAndEnvironment.md)<br>[01_03_PathsIpcStartupAndSystemServices.md](file:///Users/lmo1720/Self-App/FShot/docs/2.Design/Phase3/01_Platform_MacOS_Core/01_03_PathsIpcStartupAndSystemServices.md) | `PM1.01`, `PM1.04`, `PM1.05`<br>`PM2.01` → `PM2.09` |
| **02. Capture & Overlay** | [02_01_ScreenEnumerationAndCoordinates.md](file:///Users/lmo1720/Self-App/FShot/docs/2.Design/Phase3/02_MacOS_Capture_And_Overlay/02_01_ScreenEnumerationAndCoordinates.md)<br>[02_02_ScreenCaptureAndColorSpace.md](file:///Users/lmo1720/Self-App/FShot/docs/2.Design/Phase3/02_MacOS_Capture_And_Overlay/02_02_ScreenCaptureAndColorSpace.md)<br>[02_03_OverlaySpacesAndNotch.md](file:///Users/lmo1720/Self-App/FShot/docs/2.Design/Phase3/02_MacOS_Capture_And_Overlay/02_03_OverlaySpacesAndNotch.md) | `PM3.01` → `PM3.07` |
| **03. Hotkeys & UI Adaptation** | [03_01_GlobalHotkeysStrategy.md](file:///Users/lmo1720/Self-App/FShot/docs/2.Design/Phase3/03_MacOS_Hotkeys_And_UI_Adaptation/03_01_GlobalHotkeysStrategy.md)<br>[03_02_MinimalUiAndBuildIntegration.md](file:///Users/lmo1720/Self-App/FShot/docs/2.Design/Phase3/03_MacOS_Hotkeys_And_UI_Adaptation/03_02_MinimalUiAndBuildIntegration.md) | `PM1.02`, `PM1.03`<br>`PM3.08`, `PM3.09` |
| **04. Packaging & CI** | [04_01_AppBundleSigningAndDistribution.md](file:///Users/lmo1720/Self-App/FShot/docs/2.Design/Phase3/04_MacOS_Packaging_And_CI/04_01_AppBundleSigningAndDistribution.md)<br>[04_02_ExecutionPlanAndTesting.md](file:///Users/lmo1720/Self-App/FShot/docs/2.Design/Phase3/04_MacOS_Packaging_And_CI/04_02_ExecutionPlanAndTesting.md) | `PM4.01` → `PM4.06` |

**Hợp đồng nền kế thừa trực tiếp (chỉ đọc, không sửa):**
- [01_01_Overview.md](file:///Users/lmo1720/Self-App/FShot/docs/2.Design/Phase2/01_Platform_Abstractions/01_01_Overview.md)
- [01_02_CoreContracts.md](file:///Users/lmo1720/Self-App/FShot/docs/2.Design/Phase2/01_Platform_Abstractions/01_02_CoreContracts.md)
- [01_03_SystemIntegrationContracts.md](file:///Users/lmo1720/Self-App/FShot/docs/2.Design/Phase2/01_Platform_Abstractions/01_03_SystemIntegrationContracts.md)
- [01_04_OverlayHostStrategy.md](file:///Users/lmo1720/Self-App/FShot/docs/2.Design/Phase2/01_Platform_Abstractions/01_04_OverlayHostStrategy.md)

---

## 3. Danh mục Tổng hợp 29 Tasks (1 Task = 1 Session)

### Sub-Phase 1: Foundation, Build & Native Shim PoC (`03_10`)
- [x] **PM1.01** Khởi tạo project khung `FShot.Platform.MacOS` (`net8.0`) và `MacBootstrapStub`.
- [x] **PM1.02** Tạo `FShot.MacOS.slnf` và cập nhật nhánh điều kiện `IsOSPlatform('OSX')` trong `FShot.UI.fsproj`.
- [x] **PM1.03** Nối Composition Root tối thiểu `#elif MACOS` trong `Program.fs` và xác nhận `FShot.UI` mở được trên macOS.
- [x] **PM1.04** Khởi tạo project test `tests/FShot.Platform.MacOS.Tests` (tắt parallel nếu đụng env var) và chạy xanh test nền.
- [x] **PM1.05** Dựng khung native shim mỏng `libfshot_macos.dylib` (C ABI + script compile `arm64`/`x86_64`) và PoC nạp từ .NET 8.

### Sub-Phase 2: macOS Core Services (`03_20`)
- [x] **PM2.01** Triển khai `MacEnvironmentDetector` (phiên bản macOS, arch, `.app`/sandbox, `HasSeparateSpaces`) và `PlatformCapabilities`.
- [x] **PM2.02** Triển khai `MacTccPermissionHelper` (Screen Recording, Accessibility, deep link System Settings, macOS 15+ check).
- [x] **PM2.03** Triển khai `MacPlatformPaths` (`~/Library/...`, `~/Pictures`, `flameshot.ini`).
- [x] **PM2.04** Triển khai `MacPackageInfo` (nhận diện `MacAppBundle` / `Unpackaged`, `IsSandboxed`, đọc `CFBundleShortVersionString`).
- [x] **PM2.05** Triển khai `MacSingleInstanceService` (Unix Domain Socket, xử lý giới hạn `sun_path` 104 byte, stale socket recovery).
- [x] **PM2.06** Triển khai `MacStartupService` (`SMAppService.mainApp` cho macOS 13+ `.app`, fallback `LaunchAgents` plist).
- [x] **PM2.07** Triển khai `MacClipboardService` (`NSPasteboard` `public.png` & `public.utf8-plain-text`, kiểm chứng CLI one-shot).
- [x] **PM2.08** Triển khai `MacFileExplorerService` (`open <dir>`, `open -R <file>` highlight trong Finder, `open <url>`).
- [x] **PM2.09** Triển khai `MacNotificationService` (`UNUserNotificationCenter` cho `.app` đã ký + fallback `AvaloniaNotificationService`).

### Sub-Phase 3: Capture, Overlay, Hotkeys & UX (`03_30`)
- [x] **PM3.01** Triển khai `MacScreenEnumerator` (`CGDisplayBounds` + `NSScreen` scale/name/notch + `TryGetScreenAtCursor`).
- [x] **PM3.02** Triển khai hàm chuyển đổi pixel & chuẩn hóa màu `Display P3` → `sRGB` (`BGRA8888`).
- [x] **PM3.03** Triển khai `MacCaptureService` nhánh `ScreenCaptureKit` (`SCScreenshotManager` 14+ & `SCStream` 12.3–13.x).
- [x] **PM3.04** Triển khai fallback `CGDisplayCreateImage`, ánh xạ `CaptureError` (`PermissionDenied` / `UserCancelled`) và chụp song song đa màn hình.
- [x] **PM3.05** Triển khai `MacOverlayWindowPositioner` (`NSScreenSaverWindowLevel`, `CanJoinAllSpaces` + `FullScreenAuxiliary`, quy đổi Bottom-Left).
- [x] **PM3.06** Tích hợp chiến lược Per-Monitor Fullscreen Coordinator trên macOS & kiểm thử mixed-DPI / separate Spaces / Fullscreen apps.
- [x] **PM3.07** Xử lý né vùng khuyết camera (`safeAreaInsets.top` notch) và kiểm thử auto-hide menu bar/Dock.
- [x] **PM3.08** Triển khai `MacGlobalHotkeyService` (Carbon `RegisterEventHotKey`, bảng `kVK_*`, default tránh `Cmd+Shift+3/4/5`, skip-rebind).
- [x] **PM3.09** Tinh chỉnh UX macOS cô lập (template icon `NSStatusBar`, `LSUIElement`, kiểm tra nhãn `Cmd`/font Việt & Nhật).

### Sub-Phase 4: Packaging, Signing, CI & QA (`03_40`)
- [x] **PM4.01** Tạo bộ asset đóng gói `packaging/macos/` (`Info.plist.template`, `entitlements.plist`, `AppIcon.icns`).
- [x] **PM4.02** Viết script `build-app.sh` lắp ráp `FShot.app` self-contained (`osx-arm64` / `osx-x64`).
- [x] **PM4.03** Viết script `build-dmg.sh` đóng gói file cài đặt `.dmg` kéo-thả vào `/Applications`.
- [x] **PM4.04** Viết script `sign-and-notarize.sh` (inside-out `codesign`, Hardened Runtime, `notarytool`, `stapler`).
- [x] **PM4.05** Thiết lập workflow CI tách riêng `.github/workflows/macos-build.yml` (`macos-latest`).
- [ ] **PM4.06** Chạy ma trận QA trên máy Mac thực tế & chốt kiểm tra zero-regression Windows/Linux.
