# Platform.Common — Tổng quan Tầng Dùng chung Đa nền tảng

> Cụm tài liệu này thiết kế project `FShot.Platform.Common` (`net8.0`), nơi quy tụ các thành phần hạ tầng không phụ thuộc API đặc thù của từng hệ điều hành, được rút trích từ `FShot.Platform.Win32` và chuẩn hóa từ `FShot.UI`.

---

## 1. Mục tiêu

Qua phân tích ở `docs/1.Investigation/Phase2/001_CrossPlatform_Abstraction.md`, có nhiều module hiện đang đặt trong `FShot.Platform.Win32` nhưng bản chất thuật toán và thư viện sử dụng là **100% đa nền tảng** (chỉ khác nhau ở đường dẫn file hoặc danh sách màn hình đầu vào).

Việc gom các module này về `FShot.Platform.Common` mang lại 3 lợi ích trực tiếp:
1. **Không nhân bản logic:** Windows, Linux và macOS dùng chung một bộ đọc/ghi JSON nguyên tử, một bộ migrate `flameshot.ini`, một bộ parse phím tắt và một bộ tạo menu System Tray.
2. **Mở rộng độ phủ Unit Test trên Linux CI:** Toàn bộ test cấu hình (`ConfigStoreTests`, `MigrationTests`, `HotkeyParserTests`, `TrayIconTests`) có thể chạy trực tiếp trên Linux runner mà không cần môi trường Windows.
3. **Thu gọn `FShot.Platform.Win32` và `FShot.Platform.Linux`:** Mỗi project platform chỉ còn chứa đúng phần P/Invoke / D-Bus / Native API đặc thù.

---

## 2. Danh sách Module chuyển về `FShot.Platform.Common`

| Module gốc (Phase 1) | Vị trí mới trong `FShot.Platform.Common` | Thay đổi cần thực hiện khi chuyển |
| :--- | :--- | :--- |
| `Win32/Config/ConfigStore.fs` | `Common/Config/ConfigStore.fs` | Thay hằng cứng `%APPDATA%\FShot` bằng tham số `IPlatformPaths`. Giữ nguyên Atomic Write (`.tmp` -> `File.Move`), backup `.bad` và `FileSystemWatcher` debounce. |
| `Win32/Config/FlameshotIniParser.fs` | `Common/Config/FlameshotIniParser.fs` | Giữ nguyên 100% (thuần xử lý chuỗi). |
| `Win32/Config/FlameshotConfigMigrator.fs` | `Common/Config/FlameshotConfigMigrator.fs` | Dùng `IPlatformPaths.GetFlameshotIniCandidates()` để tìm file `flameshot.ini` trên từng OS và ánh xạ thư mục `savePath` hợp lệ. |
| `Win32/Hotkeys/HotkeyParser.fs` | `Common/Hotkeys/HotkeyParser.fs` | Tách phần biểu diễn phím logic (`KeyModifiers`, `LogicalKey`) khỏi mã Win32 Virtual-Key (`VK_*`). Hỗ trợ tên alias đa nền tảng (`Win` / `Super` / `Meta` / `Cmd`). |
| `Win32/Tray/TrayIcon.fs` | `Common/Tray/TrayIcon.fs` | Nhận `IScreenEnumerator` thay vì gọi tĩnh `FShot.Platform.Win32.Screen.ScreenEnumeration`. Dùng `Avalonia.Controls.TrayIcon` + `FShot.Rendering.Skia.Icons.TrayIconBitmap`. |
| `Win32/Capture/StubCaptureService.fs` (trong `GraphicsCapture.fs`) | `Common/Capture/StubCaptureService.fs` | Tách `StubCaptureService` (tạo ảnh lưới test/fallback khi headless) ra khỏi Win32 để dùng chung cho Headless UI Test và giai đoạn bring-up trên Linux/macOS. |

---

## 3. Phụ thuộc của `FShot.Platform.Common.fsproj`

- **TargetFramework:** `net8.0`
- **ProjectReferences:**
  - `FShot.Core`
  - `FShot.Platform.Abstractions`
  - `FShot.Rendering.Skia` (phục vụ `TrayIconBitmap` cho `TrayIcon`)
- **PackageReferences:**
  - `Avalonia` (`12.1.2` — chỉ dùng cho `Avalonia.Controls.TrayIcon` và `NativeMenu`, không kéo theo gói đặc thù OS).

---

## 4. Danh mục Tài liệu trong Cụm `02_Platform_Common`

| File | Nội dung thiết kế |
| :--- | :--- |
| `02_01_Overview.md` | Tổng quan phạm vi, ranh giới và danh mục rút trích sang `FShot.Platform.Common`. |
| `02_02_ConfigAndMigration.md` | Thiết kế tham số hóa `ConfigStore` và `FlameshotConfigMigrator` theo chuẩn đường dẫn đa nền tảng. |
| `02_03_SharedServices.md` | Thiết kế `HotkeyParser` trung gian, `TrayIconService` dùng chung và chuẩn hóa `FShotLog` an toàn trên hệ thống file read-only. |
