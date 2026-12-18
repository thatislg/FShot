# CompositionRootAndUiDecoupling — Gỡ Phụ thuộc Win32 khỏi `FShot.UI`

> Tài liệu này lập bản đồ chi tiết từng file trong `src/FShot.UI` cần chỉnh sửa để loại bỏ hoàn toàn mọi tham chiếu trực tiếp tới `FShot.Platform.Win32`, `kernel32.dll`, `user32.dll` và `explorer.exe`.

---

## 1. Thiết kế Composition Root tại `Program.fs`

`Program.fs` là điểm duy nhất trong `FShot.UI` biết đang khởi tạo bộ dịch vụ của hệ điều hành nào:

1. **Tạo Factory `PlatformBootstrap.createServices()`:**
   - Khi biên dịch với cờ `WINDOWS`: khởi tạo `Win32PlatformServices` (gồm `Win32PlatformPaths`, `CompositeCaptureService`, `Win32ScreenEnumerator`, `Win32ClipboardService`, `Win32GlobalHotkeyService`, `Win32SingleInstanceService`, `Win32StartupService`, `Win32FileExplorerService`, `AvaloniaNotificationService`, `Win32OverlayPositioner`).
   - Khi biên dịch với cờ `LINUX`: khởi tạo `LinuxPlatformServices` (tự động chọn X11 hoặc Wayland backend qua `LinuxSessionDetector`, xem cụm `04`, `05`, `06`).
2. **Cô lập `NativeConsole.AttachConsole`:**
   - Chỉ biên dịch và gọi `tryAttachConsole()` bên trong `#if WINDOWS`.
   - Trên Linux, tiến trình luôn kế thừa sẵn file descriptor `stdin(0)`, `stdout(1)`, `stderr(2)` từ terminal gọi nó (và khi khởi chạy từ `.desktop` / D-Bus thì nối tới journald/`/dev/null`), nên `Console.Out` và `Console.OpenStandardOutput()` hoạt động tự nhiên cho cả `--help` lẫn xuất ảnh raw ra `stdout` (`fshot full -r > out.png`).
3. **Gắn `PlatformServices` vào `App.Platform`:**
   - Khởi tạo `FShotLog.initialize(services.Paths.LogDir)` ngay trước khi parse CLI.
   - Gán `App.Platform <- services` để toàn bộ vòng đời ứng dụng truy xuất nhất quán (và cho phép `FShot.UI.Tests` gán `FakePlatformServices` khi chạy headless test!).

---

## 2. Bản đồ Gỡ Phụ thuộc Chi tiết cho 11 File trong `FShot.UI`

| STT | File trong `src/FShot.UI` | Phụ thuộc Win32 hiện tại | Phương án thay thế chuẩn hóa |
| :--- | :--- | :--- | :--- |
| 1 | `Logging/FShotLog.fs` | Đọc biến `TEMP`, fallback vào `AppContext.BaseDirectory` (gây lỗi trên Linux read-only `/usr`, AppImage, Flatpak). | Nhận `logDir` từ `IPlatformPaths.LogDir`; mặc định fallback an toàn vào `$XDG_CACHE_HOME/FShot/logs` hoặc `Path.GetTempPath()`. |
| 2 | `ConfigRuntime.fs` | `open FShot.Platform.Win32.Config` | Chuyển sang `FShot.Platform.Common.Config` kết hợp `App.Platform.Paths`. |
| 3 | `Program.fs` | `kernel32.dll` (`AttachConsole`), `explorer.exe`, 5 namespace `Win32.*`. | Bọc `#if WINDOWS` cho `AttachConsole`; dùng `App.Platform` cho `SingleInstance`, `Capture`, `Clipboard`, `Screens`, `FileExplorer.OpenFolder`. |
| 4 | `App.axaml.fs` | `SingleInstanceMutex: Mutex`, `explorer.exe`, 8 namespace `Win32.*`. | Đổi `SingleInstanceMutex` thành `SingleInstanceLease: IDisposable`; dùng `App.Platform.FileExplorer.OpenFolder`, `App.Platform.Hotkeys`, `TrayIconService` từ `Common`. |
| 5 | `SkiaCanvas/CaptureCanvas.axaml.fs` | `Win32.Clipboard`, `Environment.SpecialFolder.MyPictures` / `Desktop`. | Gọi `App.Platform.Clipboard.SetImagePngAsync`; lấy thư mục lưu mặc định từ `App.Platform.Paths.GetDefaultPicturesDir()`. |
| 6 | `Windows/CaptureOverlayWindow.axaml.fs` | `user32.dll` (`SetWindowPos`, `MoveWindow`, `GetWindowRect`), reflection `HWND`, `new CompositeCaptureService()`, `ScreenEnumeration`. | Ủy quyền định vị cửa sổ cho `IOverlayWindowPositioner`; nhận `CaptureResult` và `IScreenEnumerator` từ `OverlaySessionLauncher` (hỗ trợ cả Single-Window lẫn Wayland Multi-Window). |
| 7 | `Windows/NotificationWindow.axaml.fs` | Gọi `ProcessStartInfo("explorer.exe", "/select,...")`. | Gọi `App.Platform.FileExplorer.RevealFile(filePath)`. |
| 8 | `Windows/PinWindow.axaml.fs` | `Win32.Clipboard`, `Win32.Config`. | Gọi `App.Platform.Clipboard` và `Common.Config`. |
| 9 | `Windows/LauncherWindow.axaml.fs` | `Win32.Screen` (`ScreenEnumeration`). | Gọi `App.Platform.Screens.GetScreens()`. |
| 10 | `Windows/SettingsWindow.axaml.fs` | `Win32.Config`, cấu hình phím tắt & khởi động cùng Windows. | Dùng `Common.Config`, `App.Platform.Startup`, và điều chỉnh hiển thị tab Phím tắt theo `PlatformCapabilities` (xem mục 3). |
| 11 | `Windows/AboutWindow.axaml.fs` | `Win32.Startup.PackageInfo.displayVersion()`. | Gọi `App.Platform.PackageInfo.DisplayVersion` và hiển thị thêm môi trường runtime (ví dụ `Linux • Wayland` hoặc `Linux • X11`). |

---

## 3. Thích ứng Giao diện Người dùng (UI/UX) trên Linux

Mặc dù 95% giao diện Avalonia giữ nguyên, có **4 điểm UX nhỏ** cần thích ứng theo `PlatformCapabilities` để trải nghiệm trên Linux tự nhiên và chuyên nghiệp:

1. **Nhãn Phím Bổ trợ (Modifier Key Labels):**
   - Hiển thị `"Super"` thay vì `"Win"` trong bảng phím tắt (`AboutWindow` và `SettingsWindow`) khi `OsKind = Linux` (và `"Cmd"` khi `OsKind = MacOS`).
2. **Hướng dẫn Phím tắt trên Wayland (`SettingsWindow`):**
   - Khi `Capabilities.RequiresExternalShortcutSetupHint = true` (ví dụ chạy trên GNOME Wayland khi Portal `GlobalShortcuts` chưa được bật hoặc người dùng muốn dùng phím `PrtSc` hệ thống), hiển thị một khung thông tin ngắn gọn (đa ngôn ngữ `vi`/`en`/`ja`) hướng dẫn gán Custom Shortcut của hệ thống tới lệnh: `fshot gui` (hoặc `flatpak run org.fshot.FShot gui` khi `PackagingKind = LinuxFlatpak`), kèm nút Copy nhanh câu lệnh vào clipboard.
3. **Nhãn "Khởi động cùng Hệ thống" (`Localization`):**
   - Chuỗi localization hiện tại nếu nhắc chữ `"Windows"` (ví dụ *"Khởi động cùng Windows"*) cần có biến thể trung lập hoặc tham số hóa tên hệ điều hành (*"Khởi động cùng hệ thống"* / *"Launch at system startup"* / *"システム起動時に自動起動"*).
4. **Font chữ Tiếng Việt & Tiếng Nhật trên Linux:**
   - Gói `Avalonia.Fonts.Inter` đã nhúng sẵn font Latin + Tiếng Việt rất tốt.
   - Đối với giao diện Tiếng Nhật (`ja.json`) và công cụ vẽ chữ (`TextTool` trên SkiaSharp): trên Linux tối giản có thể thiếu font CJK. `DomainToSkia` / `AnnotationRenderer` cần dùng `SKFontManager.Default.MatchCharacter` để tự động fallback sang hệ họ font `Noto Sans CJK` / `DejaVu Sans` cài sẵn trên distro thay vì hardcode `"Segoe UI"` hay `"Meiryo"` của Windows.
