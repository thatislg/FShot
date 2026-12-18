# ConfigAndMigration — Tham số hóa Lưu trữ Cấu hình & Di trú Flameshot

> Tài liệu này thiết kế chi tiết việc nâng cấp `ConfigStore` và `FlameshotConfigMigrator` lên tầng `FShot.Platform.Common` để hoạt động đồng nhất trên Windows, Linux (XDG) và macOS.

---

## 1. Thiết kế `ConfigStore` Đa nền tảng

### 1.1 Loại bỏ Đường dẫn Cứng `%APPDATA%`
Trong Phase 1, `ConfigStore` tính `defaultConfigDir` bằng `Environment.SpecialFolder.ApplicationData`. Mặc dù trên .NET 8 Linux `SpecialFolder.ApplicationData` thường trỏ về `~/.config`, việc đi qua `IPlatformPaths` là bắt buộc vì:
- Cần tôn trọng biến môi trường `XDG_CONFIG_HOME` ngay cả khi được thay đổi động trong phiên test hoặc Flatpak sandbox.
- Trên macOS (Phase 3), chuẩn Apple yêu cầu `~/Library/Application Support/FShot` thay vì `~/.config`.

### 1.2 Hành vi Atomic Write trên Hệ thống File Linux (ext4 / btrfs / tmpfs)
Mẫu ghi nguyên tử hiện có trong `ConfigStore`:
1. Ghi nội dung UTF-8 vào `<configFile>.tmp` trong **cùng thư mục** với `config.json`.
2. Gọi `FileStream.Flush(flushToDisk = true)` (`fsync` trên POSIX).
3. Gọi `File.Move(tmpPath, filePath, overwrite = true)`.

**Đặc tính trên POSIX/Linux:**
- Vì `.tmp` nằm cùng thư mục với `config.json` (cùng mount point / filesystem), lời gọi `File.Move(..., overwrite = true)` ánh xạ trực tiếp xuống syscall `rename(2)` nguyên tử của nhân Linux — không bao giờ để lại file rỗng 0 byte khi sập nguồn và không cần khóa file độc quyền.
- Quyền truy cập thư mục `~/.config/FShot` khi tạo mới trên Linux được đặt mặc định theo `umask` người dùng (hoặc `0700` nếu cần bảo vệ cấu hình riêng tư).

### 1.3 Lưu ý với `FileSystemWatcher` (inotify trên Linux)
- Trên Windows, ghi đè bằng `File.Move` kích hoạt `NotifyFilters.LastWrite` hoặc `FileName`.
- Trên Linux (`inotify`), syscall `rename(2)` đè lên `config.json` phát sinh sự kiện **`Renamed` (`IN_MOVED_TO`)** chứ không phải lúc nào cũng phát sinh `Changed`!
- **Thiết kế bắt buộc trong `ConfigStore.watchConfig`:**
  - Phải đăng ký lắng nghe đồng thời cả 3 sự kiện trên `FileSystemWatcher`: **`Changed`**, **`Created`** và **`Renamed`** (lọc đúng tên file đích `"config.json"`), sau đó đi qua cùng một bộ `debounceTimer` như hiện tại. Nhờ vậy dynamic reload cấu hình trên Linux sẽ hoạt động 100% tin cậy khi ghi bằng Atomic Replace.

---

## 2. Thiết kế `FlameshotConfigMigrator` Đa nền tảng

Tính năng nhập cấu hình từ Flameshot (`FR-SYS-012`) đặc biệt có giá trị trên Linux — nơi phần lớn người dùng mục tiêu của F-Shot đang có sẵn cấu hình Flameshot!

### 2.1 Chiến lược Dò tìm File `flameshot.ini` trên Linux
`IPlatformPaths.GetFlameshotIniCandidates()` trên Linux trả về danh sách ưu tiên:
1. `$XDG_CONFIG_HOME/flameshot/flameshot.ini` (mặc định `~/.config/flameshot/flameshot.ini` — bản cài qua `apt`/`dnf`/`pacman`/AppImage).
2. `~/.var/app/org.flameshot.Flameshot/config/flameshot/flameshot.ini` (bản Flameshot cài qua Flatpak!).
3. `~/snap/flameshot/current/.config/flameshot/flameshot.ini` (bản Flameshot cài qua Snap trên Ubuntu).

Hàm tự động dò tìm lấy file đầu tiên tồn tại, đồng thời vẫn cho phép người dùng chọn file `.ini` bất kỳ qua File Picker trong `SettingsWindow`.

### 2.2 Chuẩn hóa Đường dẫn `savePath` khi Migrate
- Nếu người dùng nhập một file `flameshot.ini` hoặc `config.json` xuất từ Windows (ví dụ `savePath = "C:\\Users\\...\\Pictures"`) sang máy Linux (hoặc ngược lại):
  - Bộ chuẩn hóa kiểm tra tính hợp lệ của gốc đường dẫn trên hệ điều hành hiện tại (`Path.IsPathRooted` kết hợp kiểm tra ký tự ổ đĩa `C:\` trên POSIX).
  - Nếu đường dẫn gốc thuộc hệ điều hành khác hoặc không thể truy cập, tự động fallback an toàn về `IPlatformPaths.GetDefaultPicturesDir()` thay vì tạo thư mục mang tên `"C:\\Users..."` ngay trong thư mục hiện hành trên Linux.
