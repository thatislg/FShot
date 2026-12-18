# SharedServices — Phím tắt Logic, System Tray Dùng chung & Ghi Log An toàn

> Tài liệu này thiết kế các dịch vụ hạ tầng dùng chung còn lại trong `FShot.Platform.Common` và chuẩn hóa hệ thống ghi nhật ký `FShotLog`.

---

## 1. Bộ Phân giải Phím tắt Trung gian (`HotkeyParser`)

Trong Phase 1, `HotkeyParser` phân tích chuỗi cấu hình (ví dụ `"Ctrl+Alt+S"`, `"PrintScreen"`) thẳng sang cờ `MOD_*` và mã `VK_*` của Win32 (`user32.dll`). Khi chuyển sang `FShot.Platform.Common`:

### 1.1 Mô hình Biểu diễn Trung lập (`ParsedHotkey`)
Tách quá trình xử lý phím tắt làm 2 bước rõ ràng:
1. **Bước Chung (`FShot.Platform.Common.Hotkeys.HotkeyParser`):**
   - Chuỗi cấu hình `string` ⟷ `ParsedHotkey` gồm:
     - `Modifiers: KeyModifiers` (`Ctrl`, `Shift`, `Alt`, `Meta` — trong đó `Win`, `Super`, `Meta`, `Cmd` đều ánh xạ về cờ `Meta`, còn khi `format` để hiển thị lên UI sẽ chọn nhãn theo OS: `"Win"` trên Windows, `"Super"` trên Linux, `"Cmd"` trên macOS).
     - `Key: LogicalHotkeyKey` (Discriminated Union bao gồm: `PrintScreen`, `F1`..`F24`, `A`..`Z`, `D0`..`D9`, `Escape`, `Space`, `Insert`, `Delete`, `Home`, `End`, `PageUp`, `PageDown`, ...).
   - Giữ hàm `isDangerous(hotkey: ParsedHotkey, os: OsKind) : bool`:
     - Trên Windows: chặn `Ctrl+Alt+Delete`, `Win+L`, `Alt+Tab`, `Win+D`.
     - Trên Linux: chặn các tổ hợp chuyển TTY hệ thống (`Ctrl+Alt+F1`..`F12`), `Alt+Tab`, `Super+L`.
2. **Bước Đặc thù OS (`Win32` / `Linux.X11` / `Linux.Wayland`):**
   - `Win32`: ánh xạ `LogicalHotkeyKey` → Win32 Virtual-Key `uint32` (`VK_SNAPSHOT`, ...).
   - `Linux X11`: ánh xạ `LogicalHotkeyKey` → X11 `KeySym` (`XK_Print = 0xFF61`, ...) rồi gọi `XKeysymToKeycode`.
   - `Linux Wayland Portal`: ánh xạ `ParsedHotkey` → chuỗi chuẩn XDG Shortcut Trigger Specification (ví dụ `"<Control><Alt>s"`, `"Print"`).

---

## 2. Dịch vụ Khay Hệ thống Dùng chung (`TrayIconService`)

Module `TrayIcon.fs` hiện tại sử dụng hoàn toàn API đa nền tảng của Avalonia (`TrayIcon`, `WindowIcon`, `NativeMenu`, `NativeMenuItem`) và `TrayIconBitmap` (SkiaSharp).

### 2.1 Điều chỉnh khi chuyển sang `FShot.Platform.Common`
- Thay lời gọi tĩnh `ScreenEnumeration.getScreens()` bằng dependency `IScreenEnumerator`.
- Giữ nguyên toàn bộ kiểu `TrayCommand` và `TrayMenuText` để `App.axaml.fs` và `UiText` (đa ngôn ngữ `vi`/`en`/`ja`) không phải sửa đổi logic.

### 2.2 Hành vi Chịu lỗi trên Linux Desktop (Graceful Degradation)
- Trên Linux, Avalonia hiển thị `TrayIcon` thông qua giao thức D-Bus **StatusNotifierItem (SNI)**.
- Trên KDE Plasma, Cinnamon, MATE, XFCE và Ubuntu Desktop (có sẵn extension AppIndicator), tray icon hiển thị bình thường.
- Trên **GNOME Vanilla** (Fedora Workstation mặc định không cài extension AppIndicator) hoặc tiling WM (Sway/Hyprland chưa bật `waybar` tray):
  - Khởi tạo `TrayIcon` phải được bọc an toàn: nếu D-Bus watcher không phản hồi, ghi log cảnh báo (`[Tray] StatusNotifierWatcher not detected; daemon continues headless`) và **không làm crash daemon**.
  - Người dùng vẫn tương tác đầy đủ qua lệnh `fshot gui`, `fshot config`, hoặc mở `LauncherWindow` từ menu ứng dụng (`.desktop`).

---

## 3. Chuẩn hóa Ghi Nhật ký (`FShotLog`) cho Môi trường Linux

Qua rà soát `src/FShot.UI/Logging/FShotLog.fs`, phát hiện một lỗi tiềm ẩn nghiêm trọng khi chạy trên Linux:
- Code hiện tại đọc `Environment.GetEnvironmentVariable("TEMP")`.
- Trên Linux, biến môi trường `TEMP` **không tồn tại** (rỗng). Khi đó code fallback về `Path.Combine(AppContext.BaseDirectory, "logs")`.
- Khi F-Shot cài đặt vào `/usr/lib/fshot`, đóng gói trong **AppImage** (squashfs chỉ đọc `/tmp/.mount_FShotXXXX/usr/bin`) hoặc **Flatpak** (`/app/bin` chỉ đọc), thư mục `AppContext.BaseDirectory` là **Read-Only**, khiến `Directory.CreateDirectory(baseDir)` ném `UnauthorizedAccessException` ngay trong static constructor `FShotLog` và làm sập ứng dụng khi khởi động!

### Thiết kế Khắc phục cho `FShotLog`
1. Cho phép `FShotLog.initialize(logDir: string)` nhận đường dẫn chuẩn từ `IPlatformPaths.LogDir` ngay dòng đầu tiên của `Program.main`.
2. Trước khi `initialize` được gọi (hoặc làm giá trị mặc định an toàn):
   - Trên Linux: ưu tiên `$XDG_STATE_HOME/FShot/logs` → `$XDG_CACHE_HOME/FShot/logs` → `Path.Combine(Path.GetTempPath(), $"fshot-{uid}", "logs")`.
   - Trên Windows: giữ nguyên `%TEMP%\FShot\logs`.
   - Bọc самого `Directory.CreateDirectory` trong `try ... with` an toàn; nếu mọi thư mục đều không ghi được, chuyển sang chế độ no-op logger thay vì ném ngoại lệ làm chết tiến trình.
