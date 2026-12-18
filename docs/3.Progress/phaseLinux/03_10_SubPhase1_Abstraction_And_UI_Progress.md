# F-Shot Linux Progress — Sub-Phase 1: Cross-Platform Abstraction, Common Layer & Multi-Target UI

- **Milestones:** `P2.M01` & `P2.M02`
- **Trạng thái:** PENDING (0 / 9 tasks)
- **File tổng quan:** [03_00_Linux_Progress_Overview.md](file:///home/lmo1720/LMO-LAB/FShot/docs/3.Progress/phaseLinux/03_00_Linux_Progress_Overview.md)
- **Mục tiêu nghiệm thu Sub-Phase 1:** Tách sạch lớp phụ thuộc hệ điều hành, bảo toàn 100% hành vi của Windows Store (`FShot.Platform.Win32` + `FShot.Packaging.wapproj`), đồng thời chạy `dotnet build FShot.Linux.slnf` và `dotnet test FShot.Linux.slnf` **xanh 100%** ngay trên máy Linux.

---

## Checklist Chi tiết Sub-Phase 1

### Epic L1: Platform Abstractions (`FShot.Platform.Abstractions`)

> **Tài liệu thiết kế & Tham khảo:**
> - [01_01_Overview.md](file:///home/lmo1720/LMO-LAB/FShot/docs/2.Design/Phase2/01_Platform_Abstractions/01_01_Overview.md): Phân tầng kiến trúc, `PlatformCapabilities`, `PlatformServices`.
> - [01_02_CoreContracts.md](file:///home/lmo1720/LMO-LAB/FShot/docs/2.Design/Phase2/01_Platform_Abstractions/01_02_CoreContracts.md): Hợp đồng `ScreenInfo`, `IScreenEnumerator`, `ICaptureService`, `IClipboardService`, `IGlobalHotkeyService`.
> - [01_03_SystemIntegrationContracts.md](file:///home/lmo1720/LMO-LAB/FShot/docs/2.Design/Phase2/01_Platform_Abstractions/01_03_SystemIntegrationContracts.md): Hợp đồng `IPlatformPaths`, `IPackageInfo`, `ISingleInstanceService`, `IStartupService`, `INotificationService`, `IFileExplorerService`.
> - [01_04_OverlayHostStrategy.md](file:///home/lmo1720/LMO-LAB/FShot/docs/2.Design/Phase2/01_Platform_Abstractions/01_04_OverlayHostStrategy.md): Hợp đồng định vị cửa sổ chụp `IOverlayWindowPositioner` và 2 mô hình hiển thị Overlay.

- [ ] **PL1.01** Mở rộng `CaptureError.UserCancelled` và khởi tạo project `FShot.Platform.Abstractions` (`net8.0`) với Core Contracts.
  - [ ] Cập nhật [Capture.fs](file:///home/lmo1720/LMO-LAB/FShot/src/FShot.Core/Domain/Capture.fs): bổ sung case `UserCancelled` vào DU `CaptureError` phục vụ luồng người dùng bấm hủy trên hộp thoại quyền của Linux Wayland Portal (và cập nhật pattern matching liên quan).
  - [ ] Tạo project mới `src/FShot.Platform.Abstractions/FShot.Platform.Abstractions.fsproj` (`TargetFramework = net8.0`, chỉ tham chiếu `FShot.Core`, không phụ thuộc Avalonia hay SkiaSharp).
  - [ ] Chuyển kiểu `ScreenInfo` (cùng thuộc tính `PhysicalSize` và hàm `Contains`) từ [ScreenInfo.fs](file:///home/lmo1720/LMO-LAB/FShot/src/FShot.Platform.Win32/Screen/ScreenInfo.fs) sang `FShot.Platform.Abstractions.Screen` và khai báo interface `IScreenEnumerator` (`GetScreens`, `GetVirtualScreenBounds`, `TryGetScreenAtCursor`).
  - [ ] Khai báo `ClipboardError` và `IClipboardService` (`SetImagePngAsync`, `SetTextAsync`) trong `FShot.Platform.Abstractions.Clipboard`.
  - [ ] Khai báo `HotkeyRegistrationStatus` (`Registered`, `PartiallyRegistered`, `DelegatedToDesktopPortal`, `UnsupportedByEnvironment`) và `IGlobalHotkeyService` (`Start`, `UpdateBindings`, `Stop`, kế thừa `IDisposable`) trong `FShot.Platform.Abstractions.Hotkeys`.

- [ ] **PL1.02** Định nghĩa System Integration Contracts trong `FShot.Platform.Abstractions`.
  - [ ] Khai báo `IPlatformPaths` (`ConfigDir`, `ConfigFile`, `CacheDir`, `LogDir`, `RuntimeDir`, `GetDefaultPicturesDir`, `GetFlameshotIniCandidates`).
  - [ ] Khai báo `PackagingKind` (`Unpackaged`, `WindowsMsix`, `LinuxFlatpak`, `LinuxAppImage`, `LinuxSystemPackage`, `MacAppBundle`) và `IPackageInfo` (`PackagingKind`, `IsSandboxed`, `DisplayVersion`).
  - [ ] Chuyển `IpcMessage` (bổ sung trường `WorkingDirectory: string option` để phân giải đường dẫn tương đối từ CLI) sang `FShot.Platform.Abstractions.Lifecycle`, khai báo `SingleInstanceResult` (`FirstInstance of lease: IDisposable`, `SecondaryInstanceForwarded`, `MultipleAllowed`) và `ISingleInstanceService`.
  - [ ] Khai báo `StartupError` và `IStartupService` (`IsEnabledAsync`, `SetEnabledAsync`).
  - [ ] Khai báo `IFileExplorerService` (`OpenFolder`, `RevealFile`, `OpenUrl`) để thay thế triệt để các chỗ gọi `explorer.exe`.
  - [ ] Khai báo `NotificationPayload` và `INotificationService` (`Show`).

- [ ] **PL1.03** Định nghĩa `IOverlayWindowPositioner`, `PlatformCapabilities` và bản ghi `PlatformServices`.
  - [ ] Khai báo `OsKind` (`Windows | Linux | MacOS`), `DisplayServerKind` (`Win32Desktop | X11 | Wayland | Quartz | Headless`) và bản ghi `PlatformCapabilities` (`SupportsProgrammaticGlobalHotkeys`, `SupportsVirtualDesktopOverlay`, `SupportsSystemTray`, `RequiresExternalShortcutSetupHint`).
  - [ ] Khai báo `IOverlayWindowPositioner` nhận handle nền tảng trừu tượng (`nativeint` + handle descriptor字串) thay vì phụ thuộc Win32 `HWND`.
  - [ ] Gom toàn bộ các hợp đồng trên vào bản ghi bất biến `PlatformServices` làm điểm tiêm phụ thuộc duy nhất cho `FShot.UI`.

---

### Epic L2: Shared Platform Common & Win32 Adapter (`FShot.Platform.Common` & `Win32`)

> **Tài liệu thiết kế & Tham khảo:**
> - [02_01_Overview.md](file:///home/lmo1720/LMO-LAB/FShot/docs/2.Design/Phase2/02_Platform_Common/02_01_Overview.md): Phạm vi rút trích module từ `Win32` sang `Common`.
> - [02_02_ConfigAndMigration.md](file:///home/lmo1720/LMO-LAB/FShot/docs/2.Design/Phase2/02_Platform_Common/02_02_ConfigAndMigration.md): `ConfigStore` với `inotify` `Renamed`, dò tìm `flameshot.ini` đa nguồn và lọc đường dẫn chéo OS.
> - [02_03_SharedServices.md](file:///home/lmo1720/LMO-LAB/FShot/docs/2.Design/Phase2/02_Platform_Common/02_03_SharedServices.md): `HotkeyParser` trung gian, `TrayIconService` chịu lỗi SNI và `StubCaptureService`.

- [ ] **PL1.04** Khởi tạo `FShot.Platform.Common` (`net8.0`): chuyển và tham số hóa `ConfigStore` & `FlameshotConfigMigrator`.
  - [ ] Tạo project `src/FShot.Platform.Common/FShot.Platform.Common.fsproj` (`net8.0`, tham chiếu `FShot.Core`, `FShot.Platform.Abstractions`, `FShot.Rendering.Skia`, gói `Avalonia`).
  - [ ] Chuyển `ConfigStore.fs` từ `Win32` sang `Common`: nhận đường dẫn mặc định từ `IPlatformPaths` thay vì gắn cứng `%APPDATA%\FShot`.
  - [ ] Nâng cấp `ConfigStore.watchConfig`: đăng ký lắng nghe cả 3 sự kiện **`Changed`**, **`Created`** và **`Renamed`** trên `FileSystemWatcher` (đảm bảo bắt đúng syscall `rename(2)` `IN_MOVED_TO` của Linux `inotify` khi ghi Atomic Replace `.tmp` → `config.json`).
  - [ ] Chuyển `FlameshotIniParser.fs` và `FlameshotConfigMigrator.fs` sang `Common`: dùng `IPlatformPaths.GetFlameshotIniCandidates()` và bổ sung bước kiểm tra tính hợp lệ đường dẫn `savePath` chéo hệ điều hành (nếu nhập config Windows `C:\...` sang Linux thì tự fallback về `GetDefaultPicturesDir()`).
  - [ ] Đảm bảo toàn bộ `ConfigStoreTests` và `MigrationTests` chạy pass trên Linux.

- [ ] **PL1.05** Chuyển `HotkeyParser` trung gian, `TrayIconService` và `StubCaptureService` sang `FShot.Platform.Common`.
  - [ ] Thiết kế lại `HotkeyParser` trong `Common/Hotkeys/HotkeyParser.fs`: phân tách chuỗi phím tắt thành mô hình trung gian `ParsedHotkey` (`KeyModifiers` với alias `Win`/`Super`/`Meta`/`Cmd` + `LogicalHotkeyKey`), cập nhật `format(hotkey, osKind)` và `isDangerous(hotkey, osKind)` (chặn thêm `Ctrl+Alt+F1..F12` chuyển TTY trên Linux).
  - [ ] Chuyển `TrayIcon.fs` sang `Common/Tray/TrayIcon.fs`: tiêm `IScreenEnumerator` thay vì gọi tĩnh `Win32.Screen.ScreenEnumeration`, bọc khởi tạo `Avalonia.Controls.TrayIcon` trong khối chịu lỗi an toàn khi chạy trên môi trường Linux không có `StatusNotifierWatcher` (GNOME vanilla / tiling WM không bar).
  - [ ] Tách `StubCaptureService` sang `Common/Capture/StubCaptureService.fs` để dùng chung cho Headless UI Test và fallback đa nền tảng.

- [ ] **PL1.06** Cập nhật `FShot.Platform.Win32` thực thi toàn bộ hợp đồng `Abstractions` (Không hồi quy Windows Store).
  - [ ] Viết bộ Adapter trong `src/FShot.Platform.Win32/` ánh xạ các module hiện có sang interface mới: `Win32PlatformPaths`, `Win32PackageInfo`, `Win32ScreenEnumerator`, `Win32ClipboardService`, `Win32GlobalHotkeyService` (ánh xạ `LogicalHotkeyKey` → Win32 `VK_*`), `Win32SingleInstanceService` (bọc `Mutex` trong `IDisposable` lease), `Win32StartupService`, `Win32FileExplorerService` (`explorer.exe` & `/select`), `Win32OverlayPositioner` (`SetWindowPos`).
  - [ ] Gom factory `Win32PlatformServices.create()` trả về `PlatformServices` hoàn chỉnh cho Windows.
  - [ ] Giữ các type alias hoặc wrapper mỏng nếu cần để không phá vỡ các unit test đặc thù Win32.

---

### Epic L3: Multi-Targeting Build, UI Decoupling & Linux Headless Test (`FShot.UI`)

> **Tài liệu thiết kế & Tham khảo:**
> - [03_01_MultiTargetingAndSolution.md](file:///home/lmo1720/LMO-LAB/FShot/docs/2.Design/Phase2/03_Build_And_UI_Adaptation/03_01_MultiTargetingAndSolution.md): Chiến lược TFM theo Host OS, bảo toàn `wappublish` MSIX, native assets Skia/HarfBuzz Linux và `FShot.Linux.slnf`.
> - [03_02_CompositionRootAndUiDecoupling.md](file:///home/lmo1720/LMO-LAB/FShot/docs/2.Design/Phase2/03_Build_And_UI_Adaptation/03_02_CompositionRootAndUiDecoupling.md): Bản đồ gỡ phụ thuộc Win32 chi tiết cho 11 file trong `src/FShot.UI` và thích ứng UX/Font trên Linux.

- [ ] **PL1.07** Cấu hình Multi-targeting thông minh, sửa `FShotLog` an toàn và tạo `FShot.Linux.slnf`.
  - [ ] Cập nhật [FShotLog.fs](file:///home/lmo1720/LMO-LAB/FShot/src/FShot.UI/Logging/FShotLog.fs): thêm `FShotLog.initialize(logDir)`, bỏ hành vi fallback ghi vào `AppContext.BaseDirectory` khi biến `TEMP` rỗng (tránh crash `UnauthorizedAccessException` trên Linux `/usr/bin`, AppImage squashfs và Flatpak `/app/bin`), fallback an toàn về `$XDG_STATE_HOME/FShot/logs` hoặc `Path.GetTempPath()` và chuyển sang no-op nếu không có quyền ghi.
  - [ ] Tạo project khung `src/FShot.Platform.Linux/FShot.Platform.Linux.fsproj` (`net8.0`) cung cấp `LinuxBootstrapStub` ban đầu để thông luồng biên dịch.
  - [ ] Cập nhật [FShot.UI.fsproj](file:///home/lmo1720/LMO-LAB/FShot/src/FShot.UI/FShot.UI.fsproj):
    - [ ] Trên Linux host: `<TargetFramework>net8.0</TargetFramework>`, `<OutputType>Exe</OutputType>`, `DefineConstants` có `LINUX`, tham chiếu `FShot.Platform.Linux`, nhúng `SkiaSharp.NativeAssets.Linux` & `HarfBuzzSharp.NativeAssets.Linux`.
    - [ ] Trên Windows host: `<TargetFrameworks>net8.0-windows10.0.19041.0;net8.0</TargetFrameworks>`, giữ nguyên `<OutputType>WinExe</OutputType>`, `<ApplicationManifest>app.manifest</ApplicationManifest>`, `<AssemblyName>FShot.UI</AssemblyName>` và toàn bộ khối `<Import>` bù `nuget.g.props/targets` cho `FShot.Packaging.wapproj`.
  - [ ] Mở rộng `RuntimeIdentifiers` (`linux-x64;linux-arm64`) trên các project dùng chung, cập nhật `FShot.sln` và tạo solution filter **`FShot.Linux.slnf`** (loại trừ `FShot.Platform.Win32` và `FShot.Packaging.wapproj`).

- [ ] **PL1.08** Thiết lập Composition Root và gỡ toàn bộ phụ thuộc Win32 / `explorer.exe` khỏi 11 file trong `src/FShot.UI`.
  - [ ] [Program.fs](file:///home/lmo1720/LMO-LAB/FShot/src/FShot.UI/Program.fs): bọc `#if WINDOWS` quanh `NativeConsole.AttachConsole`/`FreeConsole`; khởi tạo `PlatformServices` theo cờ biên dịch `WINDOWS` / `LINUX` và gắn vào `App.Platform`; thay `explorer.exe` bằng `App.Platform.FileExplorer.OpenFolder`.
  - [ ] [App.axaml.fs](file:///home/lmo1720/LMO-LAB/FShot/src/FShot.UI/App.axaml.fs): đổi `SingleInstanceMutex: Mutex` sang `SingleInstanceLease: IDisposable`; xóa 8 dòng `open FShot.Platform.Win32.*`; dùng `App.Platform` và `FShot.Platform.Common.Tray`.
  - [ ] [ConfigRuntime.fs](file:///home/lmo1720/LMO-LAB/FShot/src/FShot.UI/ConfigRuntime.fs): chuyển sang `FShot.Platform.Common.Config`.
  - [ ] [CaptureCanvas.axaml.fs](file:///home/lmo1720/LMO-LAB/FShot/src/FShot.UI/SkiaCanvas/CaptureCanvas.axaml.fs): dùng `App.Platform.Clipboard.SetImagePngAsync` và `App.Platform.Paths.GetDefaultPicturesDir()`.
  - [ ] [CaptureOverlayWindow.axaml.fs](file:///home/lmo1720/LMO-LAB/FShot/src/FShot.UI/Windows/CaptureOverlayWindow.axaml.fs): xóa P/Invoke `user32.dll` (`SetWindowPos`, `MoveWindow`, `GetWindowRect`) và reflection `HWND`; chuyển sang gọi `App.Platform.OverlayPositioner`, `App.Platform.Capture` và `App.Platform.Screens` (xử lý êm ái không fallback sang ảnh stub khi gặp `CaptureError.UserCancelled`).
  - [ ] [NotificationWindow.axaml.fs](file:///home/lmo1720/LMO-LAB/FShot/src/FShot.UI/Windows/NotificationWindow.axaml.fs): thay `explorer.exe /select` bằng `App.Platform.FileExplorer.RevealFile`.
  - [ ] [PinWindow.axaml.fs](file:///home/lmo1720/LMO-LAB/FShot/src/FShot.UI/Windows/PinWindow.axaml.fs), [LauncherWindow.axaml.fs](file:///home/lmo1720/LMO-LAB/FShot/src/FShot.UI/Windows/LauncherWindow.axaml.fs), [SettingsWindow.axaml.fs](file:///home/lmo1720/LMO-LAB/FShot/src/FShot.UI/Windows/SettingsWindow.axaml.fs), [AboutWindow.axaml.fs](file:///home/lmo1720/LMO-LAB/FShot/src/FShot.UI/Windows/AboutWindow.axaml.fs): chuyển hoàn toàn sang `App.Platform` và `FShot.Platform.Common`.
  - [ ] Kiểm chứng bằng `grep -rn "Platform\.Win32\|user32\.dll\|explorer\.exe" src/FShot.UI/` chỉ còn đúng nhánh `#if WINDOWS` tại Composition Root.

- [ ] **PL1.09** Thích ứng UI/UX đa nền tảng & đưa toàn bộ Test Suite chạy xanh 100% trên Linux.
  - [ ] Cập nhật `Localization` (`vi.json`, `en.json`, `ja.json`): trung lập hóa chuỗi *"Khởi động cùng hệ thống"*, thêm nhãn phím `"Super"` cho Linux và khung hướng dẫn gán phím tắt `fshot gui` khi `Capabilities.RequiresExternalShortcutSetupHint = true` trong `SettingsWindow`.
  - [ ] Cập nhật `AboutWindow`: hiển thị thông tin môi trường runtime (ví dụ `v1.1.0 • Linux (Wayland)` hoặc `Linux (X11)`).
  - [ ] Cập nhật Skia text rendering (`DomainToSkia` / `AnnotationRenderer`): bổ sung cơ chế fallback font qua `SKFontManager.Default.MatchCharacter` để vẽ tiếng Việt và tiếng Nhật (CJK) không bị ô vuông `□` trên distro Linux không có font Windows.
  - [ ] Cập nhật `tests/FShot.UI.Tests/FShot.UI.Tests.fsproj` sang multi-target tương ứng, cấu hình `FakePlatformServices` cho `HeadlessTestSession.fs`.
  - [ ] **Verify Build & Test trên Linux:** Chạy `dotnet test FShot.Linux.slnf` xác nhận toàn bộ `FShot.Core.Tests`, `FShot.Rendering.Skia.Tests` và `FShot.UI.Tests` pass 100%; chạy thử `dotnet run --project src/FShot.UI -- config` xác nhận cửa sổ Avalonia mở mượt trên máy Linux hiện tại.
