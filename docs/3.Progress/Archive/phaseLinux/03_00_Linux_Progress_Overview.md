# F-Shot Linux — Master Progress Tracking

- **Cập nhật gần nhất:** 2026-12-21
- **Tiến độ tổng quan:** `[ 28 / 30 ] Tasks thực thi hoàn thành (93%)` — 2 task **DEFERRED** (PL3.06 Flatpak & PL3.07 Flathub, không làm theo quyết định). *(Giai đoạn Nghiên cứu & Thiết kế chi tiết 20 tài liệu tại `docs/2.Design/Phase2` đã hoàn thành 100%)*
- **Mục tiêu hiện tại:** Sub-Phase 3 **đã xong phần đóng gói AppImage + `.deb` + CI/CD (PL3.01 → PL3.05)** và 2 bug runtime (lag khi lưu setting + mở lại dialog shortcut). PL3.06/PL3.07 (Flatpak/Flathub) **tạm hoãn** — sau này tập trung thêm tính năng, không làm Flatpak.

---

## 1. Tóm tắt Trạng thái các Sub-Phase (Phase Linux)

| Sub-Phase | Milestones | Mục tiêu trọng tâm | Trạng thái | Hoàn thành | File Checklist Chi tiết |
| :--- | :---: | :--- | :---: | :---: | :--- |
| **Chuẩn bị: Investigation & Design** | — | Phân tích phần chung/riêng, kiến trúc X11/Wayland, 7 cụm thiết kế (20 file) | **DONE** | **20 / 20 (100%)** | [2.Design/Phase2](file:///home/lmo1720/LMO-LAB/FShot/docs/2.Design/Phase2) |
| **Sub-Phase 1: Cross-Platform Foundation & UI** | `P2.M01` – `P2.M02` | Tách `Abstractions` & `Common`, Adapter Win32, Multi-target `FShot.UI`, `dotnet test` xanh trên Linux | **DONE** | 9 / 9 (100%) | [03_10_SubPhase1_Abstraction_And_UI_Progress.md](file:///home/lmo1720/LMO-LAB/FShot/docs/3.Progress/phaseLinux/03_10_SubPhase1_Abstraction_And_UI_Progress.md) |
| **Sub-Phase 2: Linux Core, X11 & Wayland Backends** | `P2.M03` – `P2.M05` | XDG, Unix Socket IPC, Clipboard, Notifications, X11 (`XShm`/`XRandR`/`XGrabKey`), Wayland (`Tmds.DBus.Protocol` Portal & Multi-Window) | **DONE** | 14 / 14 (100%) | [03_20_SubPhase2_Linux_Backends_Progress.md](file:///home/lmo1720/LMO-LAB/FShot/docs/3.Progress/phaseLinux/03_20_SubPhase2_Linux_Backends_Progress.md) |
| **Sub-Phase 3: Packaging, CI/CD & Flathub Store** | `P2.M06` | `.desktop`, AppStream MetaInfo, AppImage, `.deb`, CI `Xvfb`, Flatpak Sandbox & phát hành lên Flathub | **DONE (Flatpak/Flathub deferred)** | 5 / 7 done + 2 deferred | [03_30_SubPhase3_Linux_Packaging_And_Store_Progress.md](file:///home/lmo1720/LMO-LAB/FShot/docs/3.Progress/phaseLinux/03_30_SubPhase3_Linux_Packaging_And_Store_Progress.md) |

> **Quy ước tổ chức báo cáo thực thi:** giống như `phaseWindows`, mỗi khi hoàn thành một Task hoặc đóng một Epic, báo cáo chi tiết được lưu vào thư mục con tương ứng:
> - Báo cáo Sub-Phase 1: [phaseLinux/Phase1/](file:///home/lmo1720/LMO-LAB/FShot/docs/3.Progress/phaseLinux/Phase1) (theo mẫu [03_01_Progress_Report_Template.md](file:///home/lmo1720/LMO-LAB/FShot/docs/3.Progress/phaseLinux/Phase1/03_01_Progress_Report_Template.md))
> - Báo cáo Sub-Phase 2: [phaseLinux/Phase2/](file:///home/lmo1720/LMO-LAB/FShot/docs/3.Progress/phaseLinux/Phase2)
> - Báo cáo Sub-Phase 3: [phaseLinux/Phase3/](file:///home/lmo1720/LMO-LAB/FShot/docs/3.Progress/phaseLinux/Phase3)

---

## 2. Bản đồ Truy vết Thiết kế ↔ Thực thi (Design-to-Progress Traceability Matrix)

| Cụm Thiết kế (`docs/2.Design/Phase2`) | Tài liệu Thiết kế Cụ thể | Epic & Task Thực thi Tương ứng |
| :--- | :--- | :--- |
| **01. Platform Abstractions** | [01_01_Overview.md](file:///home/lmo1720/LMO-LAB/FShot/docs/2.Design/Phase2/01_Platform_Abstractions/01_01_Overview.md)<br>[01_02_CoreContracts.md](file:///home/lmo1720/LMO-LAB/FShot/docs/2.Design/Phase2/01_Platform_Abstractions/01_02_CoreContracts.md)<br>[01_03_SystemIntegrationContracts.md](file:///home/lmo1720/LMO-LAB/FShot/docs/2.Design/Phase2/01_Platform_Abstractions/01_03_SystemIntegrationContracts.md)<br>[01_04_OverlayHostStrategy.md](file:///home/lmo1720/LMO-LAB/FShot/docs/2.Design/Phase2/01_Platform_Abstractions/01_04_OverlayHostStrategy.md) | **Epic L1:** `PL1.01`, `PL1.02`, `PL1.03` |
| **02. Platform Common** | [02_01_Overview.md](file:///home/lmo1720/LMO-LAB/FShot/docs/2.Design/Phase2/02_Platform_Common/02_01_Overview.md)<br>[02_02_ConfigAndMigration.md](file:///home/lmo1720/LMO-LAB/FShot/docs/2.Design/Phase2/02_Platform_Common/02_02_ConfigAndMigration.md)<br>[02_03_SharedServices.md](file:///home/lmo1720/LMO-LAB/FShot/docs/2.Design/Phase2/02_Platform_Common/02_03_SharedServices.md) | **Epic L2:** `PL1.04`, `PL1.05`, `PL1.06` |
| **03. Build & UI Adaptation** | [03_01_MultiTargetingAndSolution.md](file:///home/lmo1720/LMO-LAB/FShot/docs/2.Design/Phase2/03_Build_And_UI_Adaptation/03_01_MultiTargetingAndSolution.md)<br>[03_02_CompositionRootAndUiDecoupling.md](file:///home/lmo1720/LMO-LAB/FShot/docs/2.Design/Phase2/03_Build_And_UI_Adaptation/03_02_CompositionRootAndUiDecoupling.md) | **Epic L3:** `PL1.07`, `PL1.08`, `PL1.09` |
| **04. Platform Linux Core** | [04_01_OverviewAndSessionDetection.md](file:///home/lmo1720/LMO-LAB/FShot/docs/2.Design/Phase2/04_Platform_Linux_Core/04_01_OverviewAndSessionDetection.md)<br>[04_02_XdgPathsAndStartup.md](file:///home/lmo1720/LMO-LAB/FShot/docs/2.Design/Phase2/04_Platform_Linux_Core/04_02_XdgPathsAndStartup.md)<br>[04_03_UnixSocketSingleInstance.md](file:///home/lmo1720/LMO-LAB/FShot/docs/2.Design/Phase2/04_Platform_Linux_Core/04_03_UnixSocketSingleInstance.md)<br>[04_04_NotificationsClipboardAndExplorer.md](file:///home/lmo1720/LMO-LAB/FShot/docs/2.Design/Phase2/04_Platform_Linux_Core/04_04_NotificationsClipboardAndExplorer.md) | **Epic L4:** `PL2.01`, `PL2.02`, `PL2.03`, `PL2.04`<br>**Epic L5:** `PL2.05`, `PL2.06`, `PL2.07` |
| **05. Platform Linux X11** | [05_01_X11ScreenAndCapture.md](file:///home/lmo1720/LMO-LAB/FShot/docs/2.Design/Phase2/05_Platform_Linux_X11/05_01_X11ScreenAndCapture.md)<br>[05_02_X11HotkeysAndOverlay.md](file:///home/lmo1720/LMO-LAB/FShot/docs/2.Design/Phase2/05_Platform_Linux_X11/05_02_X11HotkeysAndOverlay.md) | **Epic L6:** `PL2.08`, `PL2.09`, `PL2.10` |
| **06. Platform Linux Wayland** | [06_01_DbusPortalArchitecture.md](file:///home/lmo1720/LMO-LAB/FShot/docs/2.Design/Phase2/06_Platform_Linux_Wayland/06_01_DbusPortalArchitecture.md)<br>[06_02_WaylandCaptureAndScreenMapping.md](file:///home/lmo1720/LMO-LAB/FShot/docs/2.Design/Phase2/06_Platform_Linux_Wayland/06_02_WaylandCaptureAndScreenMapping.md)<br>[06_03_WaylandOverlayAndShortcuts.md](file:///home/lmo1720/LMO-LAB/FShot/docs/2.Design/Phase2/06_Platform_Linux_Wayland/06_03_WaylandOverlayAndShortcuts.md) | **Epic L7:** `PL2.11`, `PL2.12`, `PL2.13`, `PL2.14` |
| **07. Linux Packaging & Execution** | [07_01_DesktopAssetsAndPackaging.md](file:///home/lmo1720/LMO-LAB/FShot/docs/2.Design/Phase2/07_Linux_Packaging_And_Execution/07_01_DesktopAssetsAndPackaging.md)<br>[07_02_ExecutionPlanAndTesting.md](file:///home/lmo1720/LMO-LAB/FShot/docs/2.Design/Phase2/07_Linux_Packaging_And_Execution/07_02_ExecutionPlanAndTesting.md) | **Epic L8:** `PL3.01`, `PL3.02`<br>**Epic L9:** `PL3.03`, `PL3.04`, `PL3.05`<br>**Epic L10:** `PL3.06`, `PL3.07` |

**Tài liệu điều tra gốc:**
- [001_CrossPlatform_Abstraction.md](file:///home/lmo1720/LMO-LAB/FShot/docs/1.Investigation/Phase2/001_CrossPlatform_Abstraction.md)
- [002_Linux_Platform_Investigation.md](file:///home/lmo1720/LMO-LAB/FShot/docs/1.Investigation/Phase2/002_Linux_Platform_Investigation.md)
- [003_SRS.md (Phase 1 SRS)](file:///home/lmo1720/LMO-LAB/FShot/docs/1.Investigation/Phase1/003_SRS.md) (`FR-SYS-015`, `FR-SYS-022`, `FR-SYS-023`, `FR-SH-030`)

---

## 3. Danh mục Tổng hợp 30 Tasks (Master Index)

### Sub-Phase 1: Cross-Platform Foundation & UI (`03_10`)
- [ ] **PL1.01** Mở rộng `CaptureError.UserCancelled` và khởi tạo project `FShot.Platform.Abstractions` (`net8.0`) với Core Contracts.
- [ ] **PL1.02** Định nghĩa System Integration Contracts (`IPlatformPaths`, `IPackageInfo`, `ISingleInstanceService`, `IStartupService`, `INotificationService`, `IFileExplorerService`).
- [ ] **PL1.03** Định nghĩa `IOverlayWindowPositioner`, `PlatformCapabilities` và bản ghi `PlatformServices` registry.
- [ ] **PL1.04** Khởi tạo `FShot.Platform.Common` (`net8.0`): chuyển và tham số hóa `ConfigStore` (hỗ trợ Linux `inotify` `Renamed`) & `FlameshotConfigMigrator`.
- [ ] **PL1.05** Chuyển `HotkeyParser` trung gian (`Win`/`Super`/`Cmd`), `TrayIconService` chịu lỗi SNI và `StubCaptureService` sang `FShot.Platform.Common`.
- [ ] **PL1.06** Viết lớp Adapter trong `FShot.Platform.Win32` thực thi toàn bộ hợp đồng `Abstractions` (đảm bảo không hồi quy bản Windows Store).
- [ ] **PL1.07** Cấu hình Multi-targeting thông minh cho `FShot.UI.fsproj`, chuẩn hóa `FShotLog` an toàn trên filesystem read-only và tạo `FShot.Linux.slnf`.
- [ ] **PL1.08** Thiết lập Composition Root tại `Program.fs` và gỡ toàn bộ phụ thuộc Win32 / `explorer.exe` khỏi 11 file trong `src/FShot.UI`.
- [ ] **PL1.09** Thích ứng UI/UX đa nền tảng (`SettingsWindow`, `AboutWindow`, CJK font fallback Skia) & đưa toàn bộ `dotnet test FShot.Linux.slnf` chạy xanh 100% trên Linux.

### Sub-Phase 2: Linux Core, X11 & Wayland Backends (`03_20`)
- [x] **PL2.01** Triển khai `LinuxSessionDetector` (ưu tiên Wayland trước X11 chống bẫy XWayland, nhận diện DE) và `LinuxPackageInfo`.
- [x] **PL2.02** Triển khai `LinuxPlatformPaths` chuẩn XDG Base Directory và bộ phân tích `user-dirs.dirs` (`XDG_PICTURES_DIR`).
- [x] **PL2.03** Triển khai `UnixSocketSingleInstanceService` (`$XDG_RUNTIME_DIR/fshot/fshot.sock`, quyền `0600`, tự phục hồi stale socket sau crash).
- [x] **PL2.04** Triển khai `LinuxStartupService` (XDG Autostart `.desktop` hỗ trợ đúng `$APPIMAGE` + Flatpak `org.freedesktop.portal.Background`).
- [x] **PL2.05** Triển khai `LinuxFileExplorerService` (D-Bus `org.freedesktop.FileManager1.ShowItems` highlight file + fallback `xdg-open`).
- [x] **PL2.06** Triển khai `LinuxNotificationService` (D-Bus `org.freedesktop.Notifications` kèm click action + fallback `NotificationWindow`).
- [x] **PL2.07** Triển khai `LinuxClipboardService` hai chế độ (Daemon Avalonia `IClipboard` Selection Owner + one-shot CLI `wl-copy` / `xclip`).
- [x] **PL2.08** Triển khai `X11ScreenEnumerator` (`libXrandr.so.2` RandR 1.5 `XRRGetMonitors` + quy đổi DPI `Xft.dpi` / scaling).
- [x] **PL2.09** Triển khai `X11CaptureService` (`XShmGetImage` tốc độ cao + fallback `XGetImage`, chuẩn hóa Alpha `0xFF`, dọn dẹp chặt `IPC_RMID`).
- [x] **PL2.10** Triển khai `X11GlobalHotkeyService` (`XGrabKey` 4 tổ hợp `CapsLock`/`NumLock`, bẫy lỗi `BadAccess`, wake-up pipe) & `X11OverlayWindowPositioner`.
- [x] **PL2.11** Triển khai hạ tầng D-Bus `DbusConnectionManager` và `PortalRequestExecutor` (`Tmds.DBus.Protocol`, đăng ký signal `Response` trước khi gọi method).
- [x] **PL2.12** Triển khai `WaylandPortalCaptureService` (`org.freedesktop.portal.Screenshot`, xóa file URI tạm, fallback `grim` cho wlroots) & `WaylandScreenSliceMapper` Mixed-DPI.
- [x] **PL2.13** Triển khai `WaylandMultiMonitorCoordinator` (phần logic thuần — điều phối N cửa sổ `FullScreen` đồng bộ freeze-frame trên Wayland; phần UI tạm hoãn).
- [x] **PL2.14** Triển khai `WaylandPortalHotkeyService` (`org.freedesktop.portal.GlobalShortcuts`) kết hợp D-Bus service `org.fshot.FShot` & CLI trigger.

### Sub-Phase 3: Packaging, CI/CD & Flathub Store (`03_30`)
- [x] **PL3.01** Thiết lập định danh Reverse-DNS AppID, đồng bộ `X11PlatformOptions.WmClass` / Wayland `app_id` và bộ icon chuẩn `hicolor`.
- [x] **PL3.02** Biên soạn `<AppId>.desktop` (kèm Desktop Quick Actions) và `<AppId>.metainfo.xml` đa ngôn ngữ (`vi`/`en`/`ja`) đạt chuẩn `appstreamcli validate`.
- [x] **PL3.03** Xây dựng pipeline đóng gói bản Portable **AppImage** (`linux-x64`, `linux-arm64`) và kiểm thử FUSE mount read-only.
- [x] **PL3.04** Xây dựng pipeline đóng gói **`.deb`** cho Ubuntu / Debian / Linux Mint kèm khai báo `Recommends` chuẩn.
- [x] **PL3.05** Thiết lập GitHub Actions Multi-OS CI/CD (`ubuntu-latest` chạy test headless + `xvfb-run` và `windows-latest` kiểm tra chống hồi quy).
- [ ] **PL3.06** ~~Đóng gói **Flatpak** (`org.freedesktop.Platform//24.08` + `dotnet8`), sinh `nuget-sources.json` offline và kiểm thử sandbox tối thiểu.~~ **DEFERRED — không làm (tập trung thêm tính năng).**
- [ ] **PL3.07** ~~Kiểm định `flatpak-builder-lint` và hoàn tất hồ sơ nộp phát hành chính thức lên **Flathub Store**.~~ **DEFERRED — không làm.**
