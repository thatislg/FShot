# Nghiên cứu kỹ thuật & Đóng gói cho Linux (X11 & Wayland)

> Tài liệu này tổng hợp các vấn đề kỹ thuật đặc thù khi triển khai `FShot.Platform.Linux` (Phase 2), bao gồm khác biệt giữa **X11** và **Wayland**, giải pháp cho từng capability và phương án đóng gói phân phối trên Linux.

---

## 1. Thách thức cốt lõi trên Linux: X11 vs Wayland

Khác với Windows (có một hệ thống cửa sổ thống nhất), Linux desktop hiện nay chia làm 2 kiến trúc hiển thị:
- **X11**: Kiến trúc truyền thống — cho phép ứng dụng tự do chụp màn hình, đọc tọa độ cửa sổ toàn cục, đặt cửa sổ phủ đa màn hình và bắt phím tắt toàn cục.
- **Wayland** (mặc định trên Ubuntu, Fedora, KDE Plasma 6, Hyprland, Sway...): Cô lập bảo mật giữa các ứng dụng — **cấm** app tự ý chụp màn hình, tự đặt vị trí cửa sổ toàn cục hay lắng nghe phím tắt của app khác. Mọi thao tác hệ thống phải đi qua **XDG Desktop Portal** (D-Bus) hoặc giao thức compositor.

### Cách nhận diện môi trường lúc runtime
Kiểm tra biến môi trường theo thứ tự ưu tiên:
1. `XDG_SESSION_TYPE` (`wayland` hoặc `x11`).
2. Fallback: kiểm tra `WAYLAND_DISPLAY` (có giá trị → Wayland) hoặc `DISPLAY` (có giá trị → X11).

`FShot.Platform.Linux` nên thiết kế **Backend Strategy** chọn tự động `WaylandBackend` hoặc `X11Backend` lúc khởi động (và cho phép ép dùng X11 trong config nếu user chạy qua XWayland).

---

## 2. Giải pháp chi tiết cho từng module trong `FShot.Platform.Linux`

### 2.1. Chụp màn hình (`ICaptureService`)

| Môi trường | Giải pháp kỹ thuật | Đánh giá & Lưu ý |
| :--- | :--- | :--- |
| **Wayland** | Gọi D-Bus **`org.freedesktop.portal.Screenshot`** (`Screenshot` method) thông qua thư viện thuần .NET **`Tmds.DBus.Protocol`**. | - Chuẩn chung cho GNOME, KDE, wlroots (Hyprland/Sway có `xdg-desktop-portal-wlr`/`hyprland`), hoạt động cả trong Flatpak sandbox.<br>- Portal trả về URI file ảnh PNG tạm thời → đọc vào `SKBitmap` rồi xóa file tạm.<br>- **Rất hợp với kiến trúc Freeze-Frame của F-Shot**: Portal chụp toàn màn hình trước, sau đó F-Shot hiển thị ảnh tĩnh để user crop & chú thích.<br>- Lưu ý: Lần đầu trên một số DE (GNOME/KDE) có thể hiện hộp thoại xác nhận quyền, hoặc cần đặt `interactive = false`. |
| **X11** | P/Invoke trực tiếp `libX11.so.6` (`XOpenDisplay`, `XRootWindow`, `XGetImage`) hoặc `XShmGetImage` (`libXext.so.6`) để tăng tốc độ. | - Chụp tức thì, không hiện dialog, không phụ thuộc tool ngoài.<br>- Cần chuyển đổi pixel format (thường là BGRA 32-bit trên X11) sang `SKBitmap`. |
| **Fallback (tùy chọn)** | Gọi CLI như `grim` (wlroots) nếu môi trường Wayland tối giản chưa cài portal daemon. | Chỉ dùng làm phương án dự phòng khi D-Bus Portal không phản hồi. |

### 2.2. Liệt kê màn hình & DPI (`IScreenEnumerator`)

- **Ưu tiên dùng Avalonia `Screens` API** (`ApplicationLifetime` / `Window.Screens.All`): Avalonia 12 đã đọc sẵn `Bounds`, `WorkingArea`, `Scaling` (fractional scaling trên Wayland/X11).
- **X11 bổ sung**: Nếu cần thông tin trước khi mở Window hoặc lấy tên/tỉ lệ chính xác trên multi-monitor phức tạp, dùng `libXrandr.so.2` (`XRRGetScreenResources`, `XRRGetOutputInfo`, `XRRGetCrtcInfo`).
- **Wayland**: Lưu ý tọa độ ảnh trả về từ `xdg-desktop-portal` là ảnh ghép toàn bộ các màn hình ở độ phân giải vật lý; cần đối chiếu kích thước ảnh với `Screens.All` để cắt đúng từng màn hình hoặc map tọa độ chính xác khi có fractional scaling (125%, 150%).

### 2.3. Cửa sổ Overlay (`CaptureOverlayWindow`) trên đa màn hình

Đây là khác biệt UX lớn nhất giữa Windows/X11 và Wayland:
- **Trên X11**: Hoạt động giống Windows — tạo 1 `CaptureOverlayWindow` không viền (`SystemDecorations.None`), đặt `Position` và `Width`/`Height` phủ toàn bộ virtual desktop.
- **Trên Wayland**:
  - Wayland không cho phép client tự set `Position` vượt ra ngoài 1 màn hình hoặc đè lên dock/panel bằng `xdg-shell` thông thường.
  - **Giải pháp**:
    1. Mở **1 cửa sổ `CaptureOverlayWindow` Fullscreen cho mỗi màn hình** (lấy từ `Screens.All`), mỗi cửa sổ hiển thị phần ảnh tương ứng của màn hình đó.
    2. *(Nâng cao cho wlroots/Sway/Hyprland)*: Có thể hỗ trợ `zwlr_layer_shell_v1` để phủ cả panel/bar nếu cần.

### 2.4. Phím tắt toàn cục (`IGlobalHotkeyService`)

- **Trên X11**: Dùng `XGrabKey` (`libX11.so.6`) trong một thread lắng nghe `XNextEvent` (`KeyPress`). Hỗ trợ `Print`, `Ctrl+Alt+A`, v.v.
- **Trên Wayland**: Wayland không cho phép app tự `XGrabKey` toàn cục. Giải pháp kết hợp 2 hướng:
  1. **XDG GlobalShortcuts Portal** (`org.freedesktop.portal.GlobalShortcuts` qua `Tmds.DBus.Protocol`): Hỗ trợ trên KDE Plasma, Hyprland và GNOME mới — cho phép F-Shot đăng ký shortcut qua hệ thống.
  2. **CLI / D-Bus Trigger (Chuẩn thực tế trên Linux)**: Đảm bảo lệnh `fshot gui` (gửi qua Unix Socket tới daemon đang chạy, hoặc chạy trực tiếp) phản hồi nhanh, đồng thời hướng dẫn trong `AboutWindow` / `SettingsWindow` cách user gán phím `PrtSc` trong System Settings của GNOME/KDE/Sway trỏ về `fshot gui` (đây cũng là cách Flameshot vận hành trên Wayland).

### 2.5. Clipboard (`IClipboardService`)

- **Khi có cửa sổ Avalonia đang mở** (nhấn nút Copy trên `CaptureOverlayWindow` hoặc `PinWindow`): Dùng trực tiếp `TopLevel.GetTopLevel(window).Clipboard` của Avalonia (hỗ trợ tốt cả X11 và Wayland).
- **Khi chạy CLI / Headless** (ví dụ `fshot gui -c` hoặc daemon giữ clipboard sau khi đóng overlay):
  - Trên X11/Wayland, clipboard thuộc về tiến trình đang giữ selection; nếu tiến trình thoát ngay thì clipboard bị mất.
  - Giải pháp: Giữ daemon chạy nền (đúng với kiến trúc daemon sẵn có của F-Shot), hoặc dùng `wl-copy --type image/png` (Wayland) / `xclip -selection clipboard -t image/png` (X11) khi chạy chế độ one-shot CLI.

### 2.6. Single Instance, Config, Startup, Tray & Notifications

| Thành phần | Giải pháp trên Linux |
| :--- | :--- |
| **Single Instance (`ISingleInstanceService`)** | Dùng **Unix Domain Socket** (`System.Net.Sockets.Socket` với `AddressFamily.Unix`) tại `$XDG_RUNTIME_DIR/fshot.sock` (fallback `/tmp/fshot-<uid>.sock`). Nhẹ, không cần file lock phức tạp, truyền được `ParsedCliRequest` JSON giống Named Pipe trên Windows. |
| **Config & Lưu ảnh (`IPlatformPaths`)** | Tuân thủ **XDG Base Directory Specification**:<br>- Config: `$XDG_CONFIG_HOME/FShot/` (mặc định `~/.config/FShot/`)<br>- Cache/Log: `$XDG_CACHE_HOME/FShot/` (mặc định `~/.cache/FShot/`)<br>- Thư mục ảnh mặc định: đọc `XDG_PICTURES_DIR` từ `~/.config/user-dirs.dirs`, fallback `~/Pictures/FShot/`. |
| **Startup (`IStartupService`)** | Chuẩn **XDG Autostart**: Tạo/xóa file `~/.config/autostart/fshot.desktop` với `Exec=fshot daemon` (hoặc trỏ tới đường dẫn thực thi / Flatpak command). |
| **Tray Icon** | Dùng sẵn `Avalonia.Controls.TrayIcon` (sử dụng StatusNotifierItem / D-Bus). Lưu ý: trên GNOME mặc định ẩn tray icon nếu user chưa cài extension *AppIndicator and KStatusNotifierItem Support*, vì vậy cần đảm bảo app vẫn hoạt động tốt qua CLI / Launcher ngay cả khi không có tray. |
| **Thông báo (`INotificationService`)** | Gửi D-Bus `org.freedesktop.Notifications` (`Notify` method qua `Tmds.DBus.Protocol`). Nếu D-Bus notification server không có, fallback sang `NotificationWindow` tự vẽ của Avalonia. |

---

## 3. Đóng gói & Phân phối trên Linux (tương đương Windows Store)

| Kênh phân phối | Vai trò | Đặc điểm & Yêu cầu |
| :--- | :--- | :--- |
| **Flatpak (Flathub)** | **Kênh Store chính** (tương đương Windows Store) | - Chạy sandboxed trên hầu hết distro (Ubuntu, Fedora, Arch, Mint, SteamOS), tự động cập nhật.<br>- Tích hợp tự nhiên với `xdg-desktop-portal` (Screenshot, GlobalShortcuts, FileChooser).<br>- Cần chuẩn bị: `.desktop`, AppStream metadata (`*.metainfo.xml`), icon SVG/PNG và `flatpak` YAML manifest (build từ .NET 8 SDK extension `org.freedesktop.Sdk.Extension.dotnet8`). |
| **AppImage** | **Bản Portable** (tương đương `.zip` Windows) | - Build bằng `dotnet publish -r linux-x64 --self-contained`, đóng gói 1 file `.AppImage` chạy trực tiếp không cần cài .NET runtime. |
| **`.deb` / `.rpm` / AUR** | **Package gốc theo distro** | - Phù hợp user Ubuntu/Debian, Fedora, Arch thích cài qua `apt`/`dnf`/`pacman`. Có thể tự động hóa build `.deb`/`.rpm` trên GitHub Actions. |

---

## 4. Lộ trình triển khai đề xuất cho Phase 2

1. **Bước 2.1 — Tách Abstraction & Chạy xanh UI/Test trên Linux**:
   - Tạo `FShot.Platform.Abstractions` và `FShot.Platform.Common`.
   - Tạo `FShot.Platform.Linux` bản stub/basic (Config XDG, Unix Socket SingleInstance, Startup `.desktop`).
   - Multi-target `FShot.UI` để build & chạy `dotnet test` xanh trên Linux.
2. **Bước 2.2 — Hoàn thiện Backend X11**:
   - Implement `X11CaptureService` (`XGetImage`), `X11ScreenEnumerator` (`XRandR` / Avalonia), `X11HotkeyService` (`XGrabKey`), `LinuxClipboardService`.
   - Kiểm thử đầy đủ luồng chụp → chú thích → copy/save/pin trên X11.
3. **Bước 2.3 — Hỗ trợ Wayland (D-Bus Portal)**:
   - Tích hợp `Tmds.DBus.Protocol` cho `Screenshot` Portal, `Notifications` và `GlobalShortcuts`.
   - Điều chỉnh `CaptureOverlayWindow` hỗ trợ mở fullscreen theo từng màn hình trên Wayland.
4. **Bước 2.4 — Đóng gói & CI/CD**:
   - Thiết lập GitHub Actions build `linux-x64` / `linux-arm64`.
   - Đóng gói thử nghiệm AppImage, `.deb` và Flatpak manifest để chuẩn bị nộp Flathub.
