# Phân tích Phần chung & Phần riêng (Cross-Platform Abstraction)

> Tài liệu này phân tích ranh giới giữa phần dùng chung (cross-platform) và phần đặc thù hệ điều hành (platform-specific) trong F-Shot, làm nền tảng tách `FShot.Platform.Abstractions` để hỗ trợ **Windows (Phase 1)**, **Linux (Phase 2)** và **macOS (Phase 3)**.
> Chỉ chứa **phân tích kiến trúc, ranh giới module và phương án tổ chức** — không chứa code implementation mẫu.

---

## 1. Hiện trạng phụ thuộc hệ điều hành trong codebase

Qua rà soát cấu trúc solution `FShot.sln`, mức độ sẵn sàng cross-platform hiện tại như sau:

| Project / Thành phần   | Target hiện tại              | Tình trạng              | Ghi chú                                                                                                                                                                   |
| :--------------------- | :--------------------------- | :---------------------- | :------------------------------------------------------------------------------------------------------------------------------------------------------------------------ |
| `FShot.Core`           | `net8.0`                     | **100% Cross-platform** | Pure F# (Geometry, Domain, Selection, Annotation, History, OverlayState). Không phụ thuộc OS.                                                                             |
| `FShot.Rendering.Skia` | `net8.0`                     | **100% Cross-platform** | Dùng `SkiaSharp` 4.152.0 — hỗ trợ sẵn Windows, Linux, macOS.                                                                                                              |
| `FShot.UI`             | `net8.0-windows10.0.19041.0` | **90% Cross-platform**  | Dùng Avalonia 12.1.2 (`Avalonia.Desktop`, `Avalonia.Skia`), `Argu`, `SkiaSharp`. Tuy nhiên đang bị khóa TFM Windows và `open FShot.Platform.Win32.*` trực tiếp ở ~9 file. |
| `FShot.Platform.Win32` | `net8.0-windows10.0.19041.0` | **Đặc thù Windows**     | Chứa Win32 P/Invoke, Direct3D11/DXGI, WGC, UWP Notifications, Registry/MSIX, nhưng cũng đang chứa một số logic thực chất dùng chung được.                                 |

### Các điểm đang coupling trực tiếp vào Windows trong `FShot.UI`

1. **`FShot.UI.fsproj`**:
   - Khai báo `<TargetFramework>net8.0-windows10.0.19041.0</TargetFramework>`, `<OutputType>WinExe</OutputType>`, `<RuntimeIdentifiers>win-x64;win-arm64;win-x86</RuntimeIdentifiers>`.
   - Trỏ cứng `<ProjectReference Include="..\FShot.Platform.Win32\FShot.Platform.Win32.fsproj" />`.
2. **`Program.fs`**:
   - P/Invoke `AttachConsole` / `FreeConsole` từ `kernel32.dll` (chỉ cần thiết trên Windows GUI SubSystem).
   - Gọi trực tiếp các module của `FShot.Platform.Win32` (`Capture`, `Clipboard`, `Config`, `Lifecycle`, `Screen`).
3. **Các file UI khác**:
   - `App.axaml.fs`, `ConfigRuntime.fs`, `SkiaCanvas/CaptureCanvas.axaml.fs`, `Windows/CaptureOverlayWindow.axaml.fs`, `Windows/AboutWindow.axaml.fs`, `Windows/SettingsWindow.axaml.fs`, `Windows/PinWindow.axaml.fs`, `Windows/LauncherWindow.axaml.fs` đều đang `open FShot.Platform.Win32.*` trực tiếp thay vì gọi qua interface/service.

---

## 2. Phân loại Phần chung & Phần riêng

Để tránh trùng lặp code khi mở rộng sang Linux và macOS, toàn bộ logic ngoài `Core` và `Rendering.Skia` được chia thành **3 nhóm**:

### Nhóm A: Phần dùng chung hoàn toàn (giữ trong `FShot.Core`, `FShot.Rendering.Skia`, `FShot.UI`)

- Toàn bộ domain state machine, geometry, annotation, undo/redo, export model.
- Toàn bộ Skia renderer (`ScreenshotRenderer`, `DimmingRenderer`, `SelectionRenderer`, `AnnotationRenderer`, `ToolbarRenderer`, `MagnifierRenderer`, `SceneComposer`).
- Toàn bộ giao diện Avalonia XAML (`LauncherWindow`, `SettingsWindow`, `AboutWindow`, `FileNameEditor`, `ColorSelector`, `PinWindow`, `NotificationWindow`), ViewModels, `CaptureCanvas`, `Localization` (`vi.json`, `en.json`, `ja.json`), `CliArguments` (`Argu`).

### Nhóm B: Phần dùng chung đang nằm nhầm trong `FShot.Platform.Win32` (cần chuyển về `FShot.Platform.Common` hoặc `FShot.Core`)

Các module này thực chất không phụ thuộc Win32 API (hoặc chỉ khác nhau ở đường dẫn/biểu diễn nhẹ):

| Module hiện tại                                  | Lý do có thể dùng chung                                                                                                                                        | Phần nhỏ cần tham số hóa theo OS                                                                                                            |
| :----------------------------------------------- | :------------------------------------------------------------------------------------------------------------------------------------------------------------- | :------------------------------------------------------------------------------------------------------------------------------------------ |
| `ConfigStore`                                    | Đọc/ghi JSON config thuần .NET (`System.Text.Json`).                                                                                                           | Thư mục gốc config (`%APPDATA%\FShot` trên Windows, `$XDG_CONFIG_HOME/FShot` trên Linux, `~/Library/Application Support/FShot` trên macOS). |
| `FlameshotIniParser` & `FlameshotConfigMigrator` | Parse file `.ini` của Flameshot thuần logic.                                                                                                                   | Đường dẫn tìm file `flameshot.ini` mặc định theo từng OS.                                                                                   |
| `TrayIcon`                                       | Dùng `Avalonia.Controls.TrayIcon` + `TrayIconBitmap` (Skia). Avalonia đã tự ánh xạ sang Win32 Shell_NotifyIcon, Linux StatusNotifierItem và macOS NSStatusBar. | Chỉ cần inject `IScreenEnumerator` và callback dispatch `TrayCommand`.                                                                      |
| `SaveDialog`                                     | Avalonia `TopLevel.StorageProvider.SaveFilePickerAsync` hỗ trợ native file dialog trên cả Windows, Linux (GTK/Portal) và macOS (`NSSavePanel`).                | Không cần code riêng từng OS nếu dùng `StorageProvider`.                                                                                    |
| `NotificationWindow`                             | Cửa sổ thông báo tự vẽ bằng Avalonia trong `FShot.UI`.                                                                                                         | Có thể dùng làm fallback chung cho mọi OS nếu native toast không khả dụng.                                                                  |

### Nhóm C: Phần đặc thù theo OS (cần tách thành `FShot.Platform.Abstractions` + triển khai riêng)

| Capability (Interface)        | Vai trò                                                        | Windows (`Win32`)                                                 | Linux (`Linux`)                                                     | macOS (`MacOS` - Phase 3)                                              |
| :---------------------------- | :------------------------------------------------------------- | :---------------------------------------------------------------- | :------------------------------------------------------------------ | :--------------------------------------------------------------------- |
| **`ICaptureService`**         | Chụp toàn màn hình / 1 màn hình thành bitmap.                  | WGC (`Windows.Graphics.Capture`) + Direct3D11 / DXGI.             | X11 (`XGetImage`/`XShm`) & Wayland (`xdg-desktop-portal`).          | `ScreenCaptureKit` (`SCShareableContent` / `CGDisplayCreateImage`).    |
| **`IScreenEnumerator`**       | Lấy danh sách màn hình, tọa độ logic/vật lý, DPI scale.        | Win32 `EnumDisplayMonitors` / DXGI.                               | `libXrandr` (X11) / Avalonia `Screens` (Wayland).                   | `NSScreen` / `CGGetActiveDisplayList` / Avalonia `Screens`.            |
| **`IClipboardService`**       | Đọc/ghi ảnh (PNG/DIB) và text vào clipboard hệ thống.          | `user32.dll` / `ole32.dll` (`OpenClipboard`, `SetClipboardData`). | Avalonia `Clipboard`, fallback `wl-copy` (Wayland) / `xclip` (X11). | `NSPasteboard` / Avalonia `Clipboard`.                                 |
| **`IGlobalHotkeyService`**    | Đăng ký/hủy phím tắt toàn cục (ví dụ `PrtSc`).                 | `RegisterHotKey` / `WM_HOTKEY`.                                   | `XGrabKey` (X11) / Portal `GlobalShortcuts` + CLI/D-Bus (Wayland).  | `CGEventTap` / Carbon `RegisterEventHotKey` (cần quyền Accessibility). |
| **`ISingleInstanceService`**  | Đảm bảo 1 daemon duy nhất & truyền lệnh CLI sang daemon.       | Named Mutex + Named Pipe.                                         | Unix Domain Socket (`$XDG_RUNTIME_DIR/fshot.sock`).                 | Unix Domain Socket / `NSRunningApplication` + DistributedNotification. |
| **`INotificationService`**    | Hiển thị thông báo desktop sau khi chụp/copy.                  | `Microsoft.Toolkit.Uwp.Notifications` (Toast).                    | D-Bus `org.freedesktop.Notifications` / `NotificationWindow`.       | `UNUserNotificationCenter` / `NotificationWindow`.                     |
| **`IStartupService`**         | Bật/tắt tự khởi động cùng hệ điều hành.                        | Registry `HKCU\...\Run` hoặc MSIX `StartupTask`.                  | XDG Autostart (`~/.config/autostart/fshot.desktop`).                | `SMAppService` / LaunchAgent `~/Library/LaunchAgents/*.plist`.         |
| **`IPlatformPaths`**          | Cung cấp thư mục config, cache, log, ảnh mặc định.             | `%APPDATA%`, `%LOCALAPPDATA%`, `MyPictures`.                      | XDG (`~/.config`, `~/.cache`, `XDG_PICTURES_DIR`).                  | `~/Library/Application Support`, `~/Library/Logs`, `~/Pictures`.       |
| **`IPackageInfo` (tùy chọn)** | Nhận biết chạy từ store/sandbox hay bản portable, lấy version. | MSIX `GetCurrentPackageFullName`.                                 | Flatpak (`/.flatpak-info`) / AppImage (`$APPIMAGE`) / Native.       | App Sandbox / `.app` bundle (`NSBundle`).                              |

---

## 3. Kiến trúc project mục tiêu

```
FShot/
├── src/
│   ├── FShot.Core/                     (net8.0 — Pure F# domain)
│   ├── FShot.Rendering.Skia/           (net8.0 — SkiaSharp renderers)
│   ├── FShot.Platform.Abstractions/    (net8.0 — Interfaces & DTO dùng chung)
│   ├── FShot.Platform.Common/          (net8.0 — ConfigStore, IniParser, TrayIcon logic)
│   ├── FShot.Platform.Win32/           (net8.0-windows10.0.19041.0 — Windows impl)
│   ├── FShot.Platform.Linux/           (net8.0 — Linux X11/Wayland impl)
│   ├── FShot.Platform.MacOS/           (net8.0-macos hoặc net8.0 — Phase 3)
│   └── FShot.UI/                       (Multi-target: net8.0-windows10.0.19041.0;net8.0)
└── FShot.Packaging/                    (Windows MSIX / Store)
```

### Luồng phụ thuộc (Dependency Graph)

```mermaid
flowchart TD
    UI["FShot.UI (Avalonia)"] --> Core["FShot.Core"]
    UI --> Skia["FShot.Rendering.Skia"]
    UI --> Abs["FShot.Platform.Abstractions"]
    UI --> Common["FShot.Platform.Common"]
    UI -. "Windows TFM" .-> Win32["FShot.Platform.Win32"]
    UI -. "Linux / net8.0 TFM" .-> Linux["FShot.Platform.Linux"]
    UI -. "macOS TFM (Phase 3)" .-> Mac["FShot.Platform.MacOS"]

    Win32 --> Abs
    Win32 --> Common
    Linux --> Abs
    Linux --> Common
    Mac --> Abs
    Mac --> Common
    Common --> Abs
    Common --> Core
    Common --> Skia
    Skia --> Core
```

---

## 4. Chiến lược Multi-targeting không làm vỡ Windows Store

Để việc mở rộng sang Linux/macOS không ảnh hưởng đến bản phát hành Windows Store (`FShot.Packaging.wapproj`):

1. **Giữ nguyên TFM Windows cho MSIX**: `FShot.UI.fsproj` dùng `<TargetFrameworks>net8.0-windows10.0.19041.0;net8.0</TargetFrameworks>`.
2. **ProjectReference có điều kiện trong `FShot.UI.fsproj`**:
   - Khi `$(TargetFramework) == 'net8.0-windows10.0.19041.0'`: reference `FShot.Platform.Win32`.
   - Khi `$(TargetFramework) == 'net8.0'` (và trên Linux): reference `FShot.Platform.Linux`.
3. **Composition Root tại `Program.fs`**:
   - Khởi tạo implementation tương ứng bằng `OperatingSystem.IsWindows()` / `OperatingSystem.IsLinux()` (kết hợp `#if WINDOWS` / `#if LINUX` nếu cần tránh load assembly không tồn tại) và truyền bộ `PlatformServices` vào `App` / các Window.
4. **Kiểm tra chéo bằng CI**:
   - Đảm bảo `dotnet build` và `dotnet test` chạy xanh trên cả runner `windows-latest` lẫn `ubuntu-latest` (và sau này `macos-latest`).
