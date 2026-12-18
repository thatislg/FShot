# SystemIntegrationContracts — Đường dẫn, IPC, Khởi động, Thông báo và File Explorer

> Tài liệu này đặc tả các hợp đồng tích hợp hệ điều hành cho quản lý vòng đời, đường dẫn chuẩn, thông báo và tương tác trình quản lý file trong `FShot.Platform.Abstractions`.

---

## 1. Đường dẫn Chuẩn & Thông tin Gói cài (`IPlatformPaths` & `IPackageInfo`)

### 1.1 `IPlatformPaths`
Loại bỏ toàn bộ các lời gọi rải rác tới `Environment.SpecialFolder` và biến môi trường `TEMP` trong `ConfigStore`, `CaptureCanvas`, `FShotLog`:

| Thuộc tính / Phương thức | Ý nghĩa | Windows (`Win32`) | Linux (`Linux`) | macOS (`MacOS` - Phase 3) |
| :--- | :--- | :--- | :--- | :--- |
| `ConfigDir: string` | Thư mục lưu `config.json` | `%APPDATA%\FShot` | `$XDG_CONFIG_HOME/FShot` (`~/.config/FShot`) | `~/Library/Application Support/FShot` |
| `ConfigFile: string` | Đường dẫn `config.json` | `<ConfigDir>\config.json` | `<ConfigDir>/config.json` | `<ConfigDir>/config.json` |
| `CacheDir: string` | Thư mục cache tạm | `%LOCALAPPDATA%\FShot\cache` | `$XDG_CACHE_HOME/FShot` (`~/.cache/FShot`) | `~/Library/Caches/FShot` |
| `LogDir: string` | Thư mục ghi `FShot_Current.log` | `%TEMP%\FShot\logs` | `$XDG_STATE_HOME/FShot/logs` hoặc `~/.cache/FShot/logs` | `~/Library/Logs/FShot` |
| `RuntimeDir: string` | Thư mục chứa IPC socket/lock | `%TEMP%\FShot` | `$XDG_RUNTIME_DIR/fshot` (fallback `/tmp/fshot-<uid>`) | `$TMPDIR/fshot` |
| `GetDefaultPicturesDir(): string` | Thư mục lưu ảnh mặc định | `SpecialFolder.MyPictures` | Đọc `XDG_PICTURES_DIR` (`user-dirs.dirs`), fallback `~/Pictures` | `~/Pictures` |
| `GetFlameshotIniCandidates(): string list` | Các đường dẫn tìm `flameshot.ini` để migrate | `%APPDATA%\flameshot\flameshot.ini` | `~/.config/flameshot/flameshot.ini`, `~/.var/app/org.flameshot.Flameshot/config/flameshot/flameshot.ini` | `~/.config/flameshot/flameshot.ini` |

### 1.2 `IPackageInfo`
Thay thế lời gọi trực tiếp `PackageInfo.displayVersion()` / `PackageInfo.isPackaged` trong `AboutWindow` và `StartupRegistration`:
- `PackagingKind`: `Unpackaged | WindowsMsix | LinuxFlatpak | LinuxAppImage | LinuxSystemPackage | MacAppBundle`
- `IsSandboxed: bool` (`true` đối với `WindowsMsix`, `LinuxFlatpak`, Mac App Sandbox)
- `DisplayVersion: string` — phiên bản hiển thị dạng `"1.0.0"`.

---

## 2. Single-Instance & IPC (`ISingleInstanceService`)

Trong Phase 1 (`SingleInstance.fs`), kết quả trả về gắn cứng kiểu `FirstInstance of mutex: System.Threading.Mutex`. Trên Linux, khóa single-instance là file descriptor / Unix Domain Socket listener chứ không phải Win32 Named Mutex.

- **Chuẩn hóa `IpcMessage` (chuyển sang `Abstractions`):**
  - `Arguments: string[]`
  - `Timestamp: DateTime`
  - `WorkingDirectory: string option` (hữu ích khi CLI truyền đường dẫn lưu ảnh tương đối như `-p ./shot.png` để daemon phân giải đúng thư mục gốc của lệnh gọi!).
- **Chuẩn hóa `SingleInstanceResult`:**
  - `FirstInstance of lease: IDisposable` — giữ khóa sống suốt vòng đời daemon; gọi `Dispose()` khi thoát để đóng server và xóa socket file.
  - `SecondaryInstanceForwarded` — đã gửi `IpcMessage` thành công sang daemon đang chạy; tiến trình hiện tại cần thoát với mã `0`.
  - `MultipleAllowed` — chạy độc lập (khi có cờ `--allow-multiple` hoặc khi fallback an toàn).
- **Phương thức của `ISingleInstanceService`:**
  - `Enforce(args: string[], allowMultiple: bool, cancellationToken: CancellationToken, onCommandReceived: IpcMessage -> unit) : SingleInstanceResult`

---

## 3. Tự khởi động cùng Hệ thống (`IStartupService`)

Chuẩn hóa cơ chế bật/tắt khởi động nền (`fshot daemon`) trong `SettingsWindow` và `AboutWindow`:
- **Kiểu `StartupError`:** `AccessDenied | DisabledByUserInSystemSettings | IoError of string | Unsupported of string`
- **Phương thức của `IStartupService`:**
  - `IsEnabledAsync() : Async<bool>`
  - `SetEnabledAsync(enabled: bool) : Async<Result<bool, StartupError>>` — trả về trạng thái thực tế sau khi áp dụng (hỗ trợ cả hàm bất đồng bộ `StartupTask.RequestEnableAsync` của Windows MSIX lẫn `org.freedesktop.portal.Background` của Linux Flatpak).

---

## 4. Trình quản lý File & Shell (`IFileExplorerService`)

Qua rà soát `src/FShot.UI`, hiện có **3 vị trí gọi cứng `explorer.exe`**:
1. `Program.fs` (mở thư mục lưu ảnh).
2. `App.axaml.fs` (lệnh `OpenSaveFolder` từ Tray Menu).
3. `NotificationWindow.axaml.fs` (click vào thông báo để mở thư mục và highlight file ảnh vừa chụp: `explorer.exe /select,"..."`).

Hợp đồng `IFileExplorerService` gom toàn bộ thao tác này về một mối:
- `OpenFolder(folderPath: string) : bool` — mở thư mục trong File Explorer / Nautilus / Dolphin / Finder.
- `RevealFile(filePath: string) : bool` — mở thư mục chứa file và chọn sẵn (highlight) file đó.
- `OpenUrl(url: string) : bool` — mở liên kết web trên trình duyệt mặc định.

---

## 5. Thông báo Hệ thống (`INotificationService`)

- **Kiểu `NotificationPayload`:**
  - `Title: string`
  - `Body: string`
  - `SavedFilePath: string option` (khi có đường dẫn file, click vào thông báo sẽ gọi `IFileExplorerService.RevealFile`)
  - `IsError: bool`
- **Phương thức của `INotificationService`:**
  - `Show(payload: NotificationPayload) : unit`
- **Chiến lược kết hợp UI Fallback:**
  - Trên Windows: có thể dùng `NotificationWindow` của Avalonia (như hiện tại trong Phase 1) hoặc Toast.
  - Trên Linux: ưu tiên gửi qua D-Bus `org.freedesktop.Notifications` để tích hợp native với GNOME/KDE/Dunst/Mako; nếu D-Bus lỗi hoặc không có notification daemon, tự động fallback về `NotificationWindow` của `FShot.UI`.
