# DesktopAssetsAndPackaging — Thiết kế Tài sản Desktop & Đóng gói Phân phối Linux

> Tài liệu này thiết kế cấu trúc tài sản FreeDesktop (`.desktop`, AppStream MetaInfo, Icons) và đặc tả đóng gói cho **Flatpak (Flathub)**, **AppImage** và **`.deb` / `.rpm`** — tương ứng với thư mục `FShot.Packaging` và `store/` của bản Windows Store.

---

## 1. Quy ước Định danh Ứng dụng Chuẩn Reverse-DNS (`App ID`)

Trên toàn bộ hệ sinh thái Linux hiện đại (Wayland compositor icon matching, Flatpak/Flathub, D-Bus, AppStream), mọi ứng dụng bắt buộc phải có một định danh Reverse-DNS thống nhất (ví dụ `io.github.<org>.FShot` hoặc `org.fshot.FShot` theo tên miền sở hữu):

- **Tên file `.desktop`:** `<AppId>.desktop`
- **Tên file AppStream MetaInfo:** `<AppId>.metainfo.xml`
- **Tên file Icon cài đặt:** `/usr/share/icons/hicolor/<size>x<size>/apps/<AppId>.png` (tái sử dụng script sinh icon trong `assets/icons/`)
- **`WM_CLASS` (X11) / `app_id` (Wayland) trong Avalonia:** Cấu hình `X11PlatformOptions.WmClass` và Wayland AppId trong `Program.buildAvaloniaApp()` khớp chính xác `<AppId>` để thanh Dock của GNOME / KDE hiển thị đúng icon F-Shot sắc nét thay vì icon bánh răng mặc định!

---

## 2. Cấu trúc Thư mục Đóng gói Linux Đề xuất

Song song với `FShot.Packaging/` (của Windows MSIX), bổ sung thư mục `packaging/linux/` hoàn toàn độc lập:

```
packaging/
└── linux/
    ├── desktop/
    │   ├── <AppId>.desktop                 (Menu ứng dụng + Desktop Actions: Capture GUI, Fullscreen, Settings)
    │   └── <AppId>.metainfo.xml            (Mô tả Store đa ngôn ngữ vi/en/ja, screenshots từ store/screenshots/)
    ├── flatpak/
    │   ├── <AppId>.yml                     (Flatpak Builder Manifest cho Flathub)
    │   └── nuget-sources.json              (Danh sách gói NuGet offline cho sandbox build của Flathub)
    ├── appimage/
    │   └── build-appimage.sh               (Đóng gói AppDir + appimagetool cho linux-x64 / linux-arm64)
    └── deb/
        └── build-deb.sh                    (Tạo gói .deb cho Ubuntu / Debian / Linux Mint)
```

---

## 3. Đặc tả Chi tiết Từng Kênh Đóng gói

### 3.1 Desktop Entry (`<AppId>.desktop`) với Quick Actions
Ngoài mục mở `LauncherWindow` / chạy daemon mặc định, file `.desktop` khai báo các `[Desktop Action ...]` để khi người dùng **nhấp chuột phải vào biểu tượng F-Shot trên Dock/Menu** của Ubuntu/KDE có thể bấm nhanh:
- **Take Screenshot (`Exec=fshot gui`)**
- **Capture Full Screen (`Exec=fshot full -c`)**
- **Open Configuration (`Exec=fshot config`)**

### 3.2 Flatpak / Flathub (Kênh Phân phối Store Chính)
- **Runtime & SDK:**
  - `runtime: org.freedesktop.Platform` (phiên bản `24.08` LTS hiện hành)
  - `sdk: org.freedesktop.Sdk` kèm extension `org.freedesktop.Sdk.Extension.dotnet8`
- **Quyền Sandbox Tối thiểu (`finish-args`) — Đảm bảo Đậu Kiểm duyệt Flathub:**
  - `--share=ipc` & `--socket=fallback-x11`: Hỗ trợ X11 / XShm khi người dùng chạy phiên X11 (`fallback-x11` tự chặn X11 khi chạy trên Wayland để tăng bảo mật!).
  - `--socket=wayland`: Hiển thị native Wayland sắc nét trên GNOME/KDE/Hyprland.
  - `--device=dri`: Tăng tốc phần cứng GPU (OpenGL/EGL) cho SkiaSharp canvas mượt 60–144Hz.
  - `--talk-name=org.kde.StatusNotifierWatcher`: Hiển thị icon trên System Tray.
  - `--talk-name=org.freedesktop.Notifications` & `--talk-name=org.freedesktop.FileManager1`: Thông báo desktop & highlight file ảnh vừa chụp.
  - `--filesystem=xdg-pictures`: Cho phép lưu nhanh ảnh vào thư mục `Pictures` mà không bắt mở hộp thoại Save As mỗi lần chụp.
  - *Lưu ý:* Không cần xin quyền `--filesystem=host` rộng quá mức vì `Screenshot`, `GlobalShortcuts`, `Background` và `FileChooser` (lưu ra thư mục bất kỳ ngoài `Pictures`) đã đi qua `xdg-desktop-portal` sẵn có của Flatpak!

### 3.3 AppImage (Bản Portable 1 File)
- Biên dịch bằng `dotnet publish src/FShot.UI/FShot.UI.fsproj -f net8.0 -c Release -r linux-x64 --self-contained true`.
- Nhúng kèm `libSkiaSharp.so` và `libHarfBuzzSharp.so`, nhưng **không nhúng** `libX11.so` / `libfontconfig.so` / `libfreetype.so` của hệ thống (tuân thủ danh sách excludelist chuẩn của AppImage để chạy tương thích từ Ubuntu 20.04/22.04/24.04 đến Arch/Fedora).

### 3.4 Gói `.deb` (Ubuntu / Debian / Mint)
- Cài đặt binary self-contained vào `/opt/fshot/` (hoặc `/usr/lib/fshot/`) và tạo symlink `/usr/bin/fshot` để không phụ thuộc việc distro của người dùng đã cài gói `dotnet-runtime-8.0` hay chưa.
- Khai báo `Recommends: xdg-desktop-portal, wl-clipboard | xclip` trong `DEBIAN/control` để trình quản lý gói `apt` tự động gợi ý đủ tiện ích hỗ trợ tốt nhất cho cả Wayland lẫn X11.
