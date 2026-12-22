# PathsIpcStartupAndSystemServices — Đường dẫn, IPC, Khởi động, Clipboard, Finder & Thông báo

> Tài liệu này thiết kế các dịch vụ tích hợp hệ thống cơ sở trong `FShot.Platform.MacOS`, tuân thủ đúng toàn bộ hợp đồng đã định nghĩa ở `01_03_SystemIntegrationContracts.md` và `01_02_CoreContracts.md` (không sửa đổi hợp đồng gốc).

---

## 1. Đường dẫn Chuẩn (`MacPlatformPaths`) & Gói cài (`MacPackageInfo`)

### 1.1 Ánh xạ `IPlatformPaths` theo Chuẩn macOS (Apple File System Basics)

| Thuộc tính / Phương thức | Đường dẫn macOS | Ghi chú |
| :--- | :--- | :--- |
| `ConfigDir` | `~/Library/Application Support/FShot` | Khớp thiết kế `01_03_SystemIntegrationContracts.md`. |
| `ConfigFile` | `~/Library/Application Support/FShot/config.json` | Dùng chung `ConfigStore` từ `FShot.Platform.Common`. |
| `CacheDir` | `~/Library/Caches/FShot` | Được phép xóa bởi hệ thống/dọn dẹp đĩa. |
| `LogDir` | `~/Library/Logs/FShot` | Hiển thị thuận tiện trong ứng dụng **Console.app** của macOS. |
| `RuntimeDir` | `$TMPDIR/fshot` (fallback `/tmp/fshot-<uid>`) | Phải cắt ngắn/kiểm tra độ dài đường dẫn socket (xem mục 2). |
| `GetDefaultPicturesDir()` | `~/Pictures` | Tôn trọng `SpecialFolder.MyPictures` trên macOS. |
| `GetFlameshotIniCandidates()` | `~/.config/flameshot/flameshot.ini` | Hỗ trợ migrate từ Flameshot bản macOS (Homebrew/DMG). |

### 1.2 `MacPackageInfo`
- `PackagingKind`:
  - `MacAppBundle` nếu binary chạy từ bên trong `*.app/Contents/MacOS/`.
  - `Unpackaged` nếu chạy trực tiếp từ `dotnet run` hoặc bản CLI rời.
- `IsSandboxed`: `true` nếu có biến môi trường `APP_SANDBOX_CONTAINER_ID` (khi đóng gói Mac App Store).
- `DisplayVersion`: đọc `CFBundleShortVersionString` từ `Info.plist` (nếu là `.app` bundle); fallback sang `AssemblyInformationalVersion` / `"1.0.0"`.

---

## 2. Single-Instance & IPC (`MacSingleInstanceService`)

Kế thừa trọn vẹn giao thức **Unix Domain Socket + JSON `IpcMessage`** đã chứng minh hiệu quả trên Linux (`04_03_UnixSocketSingleInstance.md`):

- **Cơ chế khóa:** tạo Unix Domain Socket listener ở `RuntimeDir`. Nếu bind thất bại vì file socket tồn tại, thử connect để kiểm tra xem daemon còn sống hay là stale socket từ phiên crash trước.
  - Nếu connect thành công → gửi `IpcMessage` (gồm `Arguments`, `Timestamp`, `WorkingDirectory`) rồi thoát với mã `0` (`SecondaryInstanceForwarded`).
  - Nếu connect thất bại (`ConnectionRefused`) → xóa file socket cũ rồi bind lại làm `FirstInstance`.
- **Lưu ý quan trọng riêng của macOS — Giới hạn `sun_path` 104 byte:**
  - Trên macOS (BSD kernel), độ dài tối đa của đường dẫn Unix socket trong `sockaddr_un.sun_path` chỉ là **104 byte** (ngắn hơn 108 byte của Linux).
  - Trong khi đó `$TMPDIR` của macOS có dạng rất dài: `/var/folders/xx/xxxxxxxxxxxxxxxxxxxxxxxxxxxx/T/`. Nếu nối thêm thư mục con dài + tên file dài, rất dễ vượt ngưỡng 104 byte và lỗi `EINVAL`/`ENAMETOOLONG`.
  - **Giải pháp:** đặt tên file socket ngắn (`fshot.sock`) và kiểm tra độ dài UTF-8 byte của đường dẫn; nếu vượt quá 96 byte (chừa biên an toàn), tự động fallback sang `/tmp/fshot-<uid>.sock` (luôn < 30 byte) với quyền thư mục/file `0700`/`0600` chỉ chủ sở hữu user đọc ghi được.

---

## 3. Tự khởi động cùng macOS (`MacStartupService`)

Chiến lược hai tầng tùy theo cách đóng gói (`MacPackageInfo.PackagingKind`):

1. **Ưu tiên 1 — `SMAppService.mainApp` (macOS 13 Ventura trở lên & `PackagingKind = MacAppBundle`):**
   - Chuẩn chính thức của Apple, hiển thị gọn gàng trong *System Settings → General → Login Items*.
   - `IsEnabledAsync()` đọc `SMAppService.mainApp.status`: `enabled` → `true`, `requiresApproval` → `false` kèm log nhắc người dùng duyệt trong Login Items.
   - `SetEnabledAsync(true/false)` gọi `register()` / `unregister()`.
   - Nếu trả lỗi yêu cầu người dùng phê duyệt thủ công → ánh xạ sang `StartupError.DisabledByUserInSystemSettings`.
2. **Ưu tiên 2 — LaunchAgent (`~/Library/LaunchAgents/org.fshot.FShot.plist`):**
   - Dùng cho macOS 12 hoặc bản chạy unpackaged/dev.
   - Tạo plist với `Label = org.fshot.FShot`, `ProgramArguments = [executablePath, "daemon"]`, `RunAtLoad = true`, `KeepAlive = false`, `LimitLoadToSessionType = Aqua`.
   - Kiểm tra trạng thái bằng sự tồn tại của file plist (và có thể đọc cờ `Disabled` nếu có).

---

## 4. Clipboard (`MacClipboardService`)

Sử dụng **`NSPasteboard.generalPasteboard`** (thông qua native shim) kết hợp hỗ trợ Avalonia Clipboard khi cần:

- **Ghi ảnh (`SetImagePngAsync`):**
  - Gọi `clearContents()` trước khi ghi.
  - Ghi trực tiếp mảng byte `pngBytes` dưới UTI chuẩn **`public.png`** (`NSPasteboardTypePNG`).
  - Có thể bỏ qua `rawResultOpt` (chỉ cần `pngBytes`), giữ đúng thiết kế của hợp đồng `IClipboardService`.
- **Ghi text (`SetTextAsync`):**
  - Ghi UTF-8 string dưới UTI chuẩn **`public.utf8-plain-text`** (`NSPasteboardTypeString`).
- **Ưu điểm kiến trúc trên macOS:**
  - Khác với X11/Wayland (nơi clipboard bị mất ngay khi tiến trình đóng), `NSPasteboard` trên macOS **được daemon `pboard` của hệ điều hành lưu giữ bền vững**. Nhờ đó các lệnh CLI one-shot (`fshot full -c`) hoàn thành và thoát ngay lập tức mà dữ liệu ảnh vẫn dán được bình thường vào Preview, Slack, Figma, VS Code...

---

## 5. Trình quản lý File & URL (`MacFileExplorerService`)

Gọi trực tiếp tiện ích chuẩn `/usr/bin/open` của macOS (không bao giờ ghép chuỗi shell, luôn truyền mảng đối số `ArgumentList` để an toàn với đường dẫn có dấu cách/tiếng Việt/Nhật):

- `OpenFolder(folderPath)`: chạy `open <folderPath>` → mở thư mục trong **Finder**.
- `RevealFile(filePath)`: chạy `open -R <filePath>` → mở cửa sổ **Finder** chứa file và **highlight (chọn sẵn)** đúng file ảnh vừa chụp.
- `OpenUrl(url)`: chạy `open <url>` → mở liên kết trên trình duyệt mặc định (Safari/Chrome/Arc...). Chỉ chấp nhận các scheme an toàn (`http`, `https`, `x-apple.systempreferences`).

---

## 6. Thông báo Hệ thống (`MacNotificationService`)

Chiến lược **Native trước, Avalonia UI fallback sau** (giống mô hình Linux `04_04`):

1. **Điều kiện kích hoạt `UNUserNotificationCenter`:**
   - Chỉ kích hoạt khi `PackagingKind = MacAppBundle` (có `CFBundleIdentifier` hợp lệ và bundle được ký — vì macOS sẽ throw Objective-C exception hoặc crash nếu gọi `UNUserNotificationCenter.currentNotificationCenter` từ một raw executable không nằm trong `.app` bundle!).
2. **Khi không đủ điều kiện hoặc người dùng từ chối quyền notification:**
   - Tự động chuyển tiếp sang `AvaloniaNotificationService` (`NotificationWindow` có sẵn trong `FShot.UI`), giữ nguyên tính năng click vào thông báo để gọi `IFileExplorerService.RevealFile`.
3. **Tương tác click trên thông báo native:**
   - Gắn `SavedFilePath` vào `userInfo` của `UNNotificationContent`.
   - Khi delegate `didReceiveNotificationResponse` kích hoạt, gọi `MacFileExplorerService.RevealFile(savedFilePath)`.
