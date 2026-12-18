# Platform.Abstractions — Tổng quan thiết kế

> Cụm tài liệu này thiết kế chi tiết project `FShot.Platform.Abstractions` (`net8.0`) — lớp hợp đồng (contracts) tách biệt hoàn toàn `FShot.UI` khỏi các chi tiết hệ điều hành để phục vụ **Windows (Phase 1)**, **Linux (Phase 2)** và **macOS (Phase 3)**.  
> **Nguyên tắc tài liệu:** Tập trung vào phân tầng kiến trúc, ranh giới trách nhiệm, hợp đồng kiểu dữ liệu và bất biến hệ thống.

---

## 1. Mục đích và Nguyên tắc Thiết kế

Trong Phase 1, `FShot.UI` gọi trực tiếp các module tĩnh và lớp cụ thể trong `FShot.Platform.Win32`, đồng thời chứa một số P/Invoke nội bộ (`kernel32.dll`, `user32.dll`, gọi `explorer.exe`). Khi mở rộng sang Linux và macOS, `FShot.Platform.Abstractions` được đặt ra với các nguyên tắc:

1. **Giữ nguyên sự tinh khiết của `FShot.Core`:**
   - `FShot.Core` tiếp tục chỉ chứa pure F# domain (`Geometry`, `Domain`, `State`).
   - Những kiểu domain đã nằm đúng chỗ như `ICaptureService`, `CaptureResult`, `CaptureError`, `AppConfig`, `ConfigSnapshot` được **giữ nguyên trong `FShot.Core.Domain`** để không phá vỡ bất kỳ unit test nào của Phase 1.
2. **Không phụ thuộc Avalonia hay SkiaSharp ở tầng Abstractions:**
   - `FShot.Platform.Abstractions` chỉ phụ thuộc duy nhất vào `FShot.Core` và BCL `net8.0`.
   - Mọi dữ liệu hình ảnh trao đổi qua tầng này sử dụng byte array (`byte[]` PNG hoặc `CaptureResult` raw pixel) thay vì kiểu `SKBitmap` hay `Avalonia.Media.Imaging.Bitmap`, trừ hợp đồng `IOverlayWindowHost` nằm ở ranh giới UI (xem `01_04_OverlayHostStrategy.md`).
3. **Thiết kế theo Capability (Khả năng của nền tảng):**
   - Không giả định mọi OS đều hỗ trợ mọi tính năng như nhau. Ví dụ: Wayland hạn chế tự đăng ký global hotkey hoặc tự đặt tọa độ cửa sổ đa màn hình; GNOME có thể không hiển thị system tray mặc định.
   - Mỗi service hoặc `PlatformCapabilities` công bố rõ khả năng thực tế tại runtime để `FShot.UI` tự điều chỉnh giao diện (ẩn nút không khả dụng hoặc hiện hướng dẫn cấu hình phím tắt của DE).

---

## 2. Vị trí trong Kiến trúc Phân tầng

```mermaid
flowchart TD
    Core["FShot.Core (net8.0)"]
    Abs["FShot.Platform.Abstractions (net8.0)"]
    Common["FShot.Platform.Common (net8.0)"]
    Skia["FShot.Rendering.Skia (net8.0)"]
    Win32["FShot.Platform.Win32 (net8.0-windows)"]
    Linux["FShot.Platform.Linux (net8.0)"]
    Mac["FShot.Platform.MacOS (Phase 3)"]
    UI["FShot.UI (Multi-target)"]

    Abs --> Core
    Skia --> Core
    Common --> Abs
    Common --> Skia
    Win32 --> Abs
    Win32 --> Common
    Linux --> Abs
    Linux --> Common
    Mac --> Abs
    Mac --> Common
    UI --> Abs
    UI --> Common
    UI --> Skia
    UI -. "Compile/Runtime Binding" .-> Win32
    UI -. "Compile/Runtime Binding" .-> Linux
```

---

## 3. Gom nhóm Hợp đồng (`PlatformServices` Registry)

Thay vì truyền rời rạc 9–10 dependency qua từng constructor của Avalonia Window, toàn bộ dịch vụ nền tảng được gom vào một bản ghi bất biến `PlatformServices` khởi tạo một lần duy nhất tại Composition Root (`Program.fs`):

| Nhóm | Thành phần trong `PlatformServices` | Nguồn định nghĩa |
| :--- | :--- | :--- |
| **Thông tin & Khả năng** | `Capabilities: PlatformCapabilities` | `FShot.Platform.Abstractions` |
| **Đường dẫn & Gói cài** | `Paths: IPlatformPaths`, `PackageInfo: IPackageInfo` | `FShot.Platform.Abstractions` |
| **Màn hình & Chụp** | `Screens: IScreenEnumerator`, `Capture: ICaptureService` | `Abstractions` & `FShot.Core.Domain` |
| **Tương tác Hệ thống** | `Clipboard: IClipboardService`, `Hotkeys: IGlobalHotkeyService` | `FShot.Platform.Abstractions` |
| **Vòng đời & Khởi động** | `SingleInstance: ISingleInstanceService`, `Startup: IStartupService` | `FShot.Platform.Abstractions` |
| **Shell & Thông báo** | `FileExplorer: IFileExplorerService`, `Notifications: INotificationService` | `FShot.Platform.Abstractions` |

### Mô hình `PlatformCapabilities`

Bản ghi `PlatformCapabilities` mô tả đặc tính môi trường đang chạy:
- `OsKind`: `Windows | Linux | MacOS`
- `DisplayServer`: `Win32Desktop | X11 | Wayland | Quartz`
- `SupportsProgrammaticGlobalHotkeys`: `bool` (`true` trên Win32/X11; trên Wayland phụ thuộc Portal `GlobalShortcuts`)
- `SupportsVirtualDesktopOverlay`: `bool` (`true` trên Win32/X11; `false` trên Wayland vì cần per-monitor fullscreen)
- `SupportsSystemTray`: `bool` (cảnh báo khi chạy trên môi trường thiếu StatusNotifierWatcher)
- `RequiresExternalShortcutSetupHint`: `bool` (bật gợi ý gán phím `fshot gui` trong `SettingsWindow` / `AboutWindow` trên Wayland)

---

## 4. Danh mục Tài liệu trong Cụm `01_Platform_Abstractions`

| File | Nội dung thiết kế |
| :--- | :--- |
| `01_01_Overview.md` | Tổng quan phân tầng, `PlatformServices` và `PlatformCapabilities`. |
| `01_02_CoreContracts.md` | Đặc tả `ScreenInfo`, `IScreenEnumerator`, `ICaptureService`, `IClipboardService`, `IGlobalHotkeyService`. |
| `01_03_SystemIntegrationContracts.md` | Đặc tả `IPlatformPaths`, `IPackageInfo`, `ISingleInstanceService`, `IStartupService`, `INotificationService`, `IFileExplorerService`. |
| `01_04_OverlayHostStrategy.md` | Chiến lược hiển thị và định vị cửa sổ Overlay đa màn hình (`IOverlayWindowHost`) cho Win32, X11 và Wayland. |
