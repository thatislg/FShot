# MinimalUiAndBuildIntegration — Điểm nối Tối thiểu vào `FShot.UI` & Thích ứng UX macOS

> Tài liệu này xác định **chính xác phạm vi tối thiểu** được phép thêm vào `FShot.UI` và cấu trúc solution để tích hợp macOS mà **không thay đổi bất kỳ hành vi nào của Windows và Linux**.

---

## 1. Nguyên tắc "Phẫu thuật Tối thiểu" (Minimal Surface Area)

Để đảm bảo tuyệt đối cam kết không hồi quy Windows/Linux:
- **Không** refactor lại các Window hiện có (`CaptureOverlayWindow`, `SettingsWindow`, `AboutWindow`, `LauncherWindow`, `PinWindow`, `NotificationWindow`).
- Mọi khác biệt build chỉ được đặt bên trong điều kiện `$([MSBuild]::IsOSPlatform('OSX'))` hoặc `#elif MACOS`.
- Mọi nhánh `#if WINDOWS` và `#if LINUX` hiện tại giữ nguyên từng dòng logic.

---

## 2. Bản đồ Thay đổi Tối thiểu Trong Solution & `FShot.UI`

| File | Thay đổi duy nhất được phép | Ảnh hưởng tới Windows / Linux |
| :--- | :--- | :--- |
| **`FShot.sln`** | Thêm project mới `FShot.Platform.MacOS` (hoặc quản lý qua `FShot.MacOS.slnf` riêng trước). | **Không** (chỉ Windows/VS đọc `FShot.sln`, và `FShot.Linux.slnf` không bị đụng tới). |
| **`FShot.MacOS.slnf`** *(file mới)* | Lọc gồm `FShot.Core`, `FShot.Rendering.Skia`, `FShot.Platform.Abstractions`, `FShot.Platform.Common`, `FShot.Platform.MacOS`, `FShot.UI` và các project test tương thích. | **Không.** |
| **`src/FShot.UI/FShot.UI.fsproj`** | Bổ sung điều kiện `IsOSPlatform('OSX')`:<br>- `OutputType`: `Exe` (như Linux để CLI stdout `--help`/`--raw` chạy tự nhiên).<br>- `TargetFramework`: `net8.0`.<br>- `DefineConstants`: thêm `MACOS`.<br>- `RuntimeIdentifiers`: mở rộng thêm `osx-x64;osx-arm64`.<br>- `ProjectReference`: chỉ nạp `FShot.Platform.MacOS` khi `IsOSPlatform('OSX')`.<br>- Native Skia/HarfBuzz assets macOS nếu cần (gói `SkiaSharp.NativeAssets.macOS` đã có trong `SkiaSharp` metapackage — kiểm chứng khi PoC). | **Không.** Mọi điều kiện Windows (`wapproj`/MSIX) và Linux (`LINUX`) giữ nguyên 100%. |
| **`src/FShot.UI/Program.fs`** | Đổi khối `#if WINDOWS ... #else ... #endif` ở 2 chỗ (import namespace & khởi tạo `App.Platform`) thành `#if WINDOWS ... #elif MACOS ... #else` (Linux vẫn giữ ở `#else` hoặc `#elif LINUX`).<br>Tùy chọn thêm `AvaloniaPlatformOptions` / `MacOSPlatformOptions` trong `#if MACOS` của `buildAvaloniaApp()`. | **Không.** |

*Tổng cộng chỉ có **2 file hiện hữu** (`FShot.UI.fsproj` và `Program.fs`) nhận thêm nhánh điều kiện macOS.*

---

## 3. Các Điểm Thích ứng UX Đặc thù macOS (Thiết kế Cô lập)

### 3.1 Chế độ Menu Bar App (`LSUIElement`)
- Khi chạy daemon nền trên macOS, ứng dụng chụp màn hình chuẩn mực (Shottr, CleanShot X, Flameshot macOS) đặt `LSUIElement = true` trong `Info.plist` để:
  - **Không chiếm chỗ trên thanh Dock.**
  - Chỉ hiển thị biểu tượng gọn gàng trên **Menu Bar** (`NSStatusBar`) góc trên bên phải.
- Khi người dùng mở cửa sổ `SettingsWindow` hoặc `AboutWindow`, cửa sổ vẫn nổi bình thường phía trước (kích hoạt qua `NSApp.activateIgnoringOtherApps`).

### 3.2 Biểu tượng Tray (`NSStatusBar` Template Image)
- Thanh menu bar của macOS tự đổi nền sáng/tối theo hình nền hoặc Light/Dark mode.
- Thiết kế riêng bộ icon monochrome đơn sắc (kèm cờ template image `IsTemplate = true` khi xuất qua `NSStatusBar`) trong `packaging/macos/` hoặc cấu hình qua `FShot.Platform.MacOS` — **không sửa** bộ icon màu hiện có của Windows và Linux.

### 3.3 Nhãn Phím Bổ trợ & Phím tắt Nội bộ
- Trong bảng hướng dẫn / hiển thị phím tắt trên macOS, sử dụng đúng ký hiệu Apple:
  - `Meta` → **`Cmd` (`⌘`)**
  - `Alt` → **`Option` (`⌥`)**
  - `Ctrl` → **`Control` (`⌃`)**
  - `Shift` → **`Shift` (`⇧`)**
- Trong trình chỉnh sửa chú thích / overlay, người dùng macOS quen bấm **`Cmd+C`**, **`Cmd+S`**, **`Cmd+Z`**, **`Cmd+Shift+Z`**, **`Cmd+Q`**. Vì `Avalonia` nhận `KeyModifiers.Meta` cho phím Command trên macOS, việc hỗ trợ alias `Meta` song song với `Control` có thể cấu hình riêng theo `OsKind = MacOS` ở giai đoạn hoàn thiện UX (sau khi core capture/overlay đã chạy xanh).

### 3.4 Font Chữ Tiếng Việt & Tiếng Nhật
- Giao diện Avalonia đã nhúng sẵn `Avalonia.Fonts.Inter` (hỗ trợ tốt Latin + Tiếng Việt).
- Với tiếng Nhật (`ja.json`) và `TextTool` trên SkiaSharp: macOS có sẵn hệ font chất lượng cao (`Hiragino Sans`, `PingFang SC/TC`, `SF Pro`). `SKFontManager.Default.MatchCharacter` sẽ tự động tìm glyph đúng mà không cần nhúng thêm font CJK nặng vào bundle.

### 3.5 Chuẩn Hóa Tên "Khởi động cùng Hệ thống"
- Không sửa key localization cũ của Windows/Linux nếu có nguy cơ làm lệch snapshot test; nếu cần câu chữ chuẩn macOS (*"Khởi động khi đăng nhập macOS"* / *"Open at login"*), dùng nhánh hiển thị theo `OsKind = MacOS` hoặc tái sử dụng chuỗi trung lập hệ thống đã được chuẩn hóa ở Phase 2.
