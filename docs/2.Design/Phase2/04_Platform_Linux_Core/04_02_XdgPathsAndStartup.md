# XdgPathsAndStartup — Thiết kế Chuẩn Đường dẫn XDG & Tự khởi động trên Linux

> Tài liệu này đặc tả `LinuxPlatformPaths` (tuân thủ XDG Base Directory Specification & `xdg-user-dirs`) và `LinuxStartupService` cho cả môi trường cài đặt trực tiếp, AppImage và Flatpak.

---

## 1. Thiết kế `LinuxPlatformPaths`

### 1.1 Quy tắc Phân giải Biến Môi trường XDG
Theo đúng đặc tả FreeDesktop XDG Base Directory, một biến môi trường XDG chỉ được chấp nhận khi **không rỗng và là đường dẫn tuyệt đối** (`Path.IsPathFullyQualified`); nếu rỗng hoặc là đường dẫn tương đối thì phải dùng đường dẫn mặc định tính từ `$HOME`:

| Thuộc tính | Biến ưu tiên | Giá trị mặc định khi biến trống | Kết quả cho F-Shot |
| :--- | :--- | :--- | :--- |
| `ConfigDir` | `$XDG_CONFIG_HOME` | `$HOME/.config` | `<base>/FShot` |
| `CacheDir` | `$XDG_CACHE_HOME` | `$HOME/.cache` | `<base>/FShot` |
| `LogDir` | `$XDG_STATE_HOME` | `$HOME/.local/state` | `<base>/FShot/logs` |
| `RuntimeDir` | `$XDG_RUNTIME_DIR` | `/tmp/fshot-<uid>` (quyền `0700`) | `<base>/fshot` |

*Lưu ý bảo mật cho `RuntimeDir` fallback:* Nếu chạy trên distro tối giản không có `systemd-logind` (`$XDG_RUNTIME_DIR` chưa được đặt), thư mục fallback `/tmp/fshot-<uid>` (lấy `<uid>` qua syscall `geteuid()`) bắt buộc phải được tạo và kiểm tra quyền sở hữu thuộc đúng `uid` hiện tại cùng mode `0700` (`UnixFileMode.UserRead | UserWrite | UserExecute`) để chống tấn công symlink / chiếm quyền IPC socket từ user khác trên cùng máy.

### 1.2 Phân giải Thư mục Ảnh Mặc định (`GetDefaultPicturesDir`)
Trên Linux có bản địa hóa ngôn ngữ hệ thống, thư mục ảnh của người dùng có thể là `~/Pictures`, `~/Hình ảnh`, hoặc `~/画像`. Không được hardcode `"~/Pictures"` ngay từ đầu:
1. Kiểm tra biến môi trường `XDG_PICTURES_DIR` (nếu có và tuyệt đối).
2. Nếu không có, đọc file `$XDG_CONFIG_HOME/user-dirs.dirs` (mặc định `~/.config/user-dirs.dirs`), tìm dòng bắt đầu bằng `XDG_PICTURES_DIR="..."`, thay thế tiền tố `$HOME` bằng thư mục nhà thực tế.
3. Nếu thư mục tìm được tồn tại, trả về đường dẫn đó (hoặc thư mục con `FShot` tùy cấu hình lưu nhanh).
4. Fallback cuối cùng: `$HOME/Pictures` (và nếu không tồn tại thì `$HOME`).

---

## 2. Thiết kế Tự khởi động (`LinuxStartupService`)

Trên Linux có **2 cơ chế tự khởi động** hoàn toàn khác nhau tùy thuộc ứng dụng có chạy trong Flatpak sandbox hay không:

### 2.1 Trường hợp Native Package / Portable / AppImage (XDG Autostart `.desktop`)
- **Vị trí file:** `$XDG_CONFIG_HOME/autostart/org.fshot.FShot.desktop` (mặc định `~/.config/autostart/org.fshot.FShot.desktop`).
- **Kiểm tra `IsEnabledAsync()`:** File tồn tại **và** không chứa dòng `Hidden=true` hay `X-GNOME-Autostart-enabled=false`.
- **Xác định đường dẫn `Exec=` chính xác:**
  - Nếu `PackagingKind = LinuxAppImage`: **bắt buộc** dùng giá trị biến môi trường `$APPIMAGE` (ví dụ `"/home/user/Applications/FShot-x86_64.AppImage" daemon`), bọc ngoặc kép nếu đường dẫn có khoảng trắng. Tuyệt đối không dùng `Environment.ProcessPath` vì trong AppImage nó trỏ tới mount FUSE tạm thời `/tmp/.mount_FShotXXXXXX/usr/bin/fshot`!
  - Nếu `LinuxSystemPackage` hoặc `Unpackaged`: dùng `Environment.ProcessPath` kèm tham số `daemon` (ví dụ `/usr/bin/fshot daemon`).
- **Bật (`SetEnabledAsync(true)`):** Ghi nguyên tử file `.desktop` chuẩn UTF-8 với `Type=Application`, `Name=F-Shot`, `Exec=<command> daemon`, `Icon=org.fshot.FShot`, `Terminal=false`, `X-GNOME-Autostart-enabled=true`, `StartupNotify=false`.
- **Tắt (`SetEnabledAsync(false)`):** Xóa file `~/.config/autostart/org.fshot.FShot.desktop` nếu tồn tại.

### 2.2 Trường hợp Flatpak Sandbox (`org.freedesktop.portal.Background`)
Trong Flatpak, ứng dụng bị cô lập không được phép tự ghi vào `~/.config/autostart` của host:
- Khi `PackagingKind = LinuxFlatpak`, `LinuxStartupService` gọi D-Bus **`org.freedesktop.portal.Background.RequestBackground`** với cờ `autostart = enabled` và `commandline = ["fshot", "daemon"]`.
- Nếu người dùng từ chối quyền chạy nền trong cài đặt Flatpak của hệ thống, Portal trả về response code từ chối → ánh xạ sang `Error StartupError.DisabledByUserInSystemSettings` để `SettingsWindow` thông báo rõ cho người dùng.
