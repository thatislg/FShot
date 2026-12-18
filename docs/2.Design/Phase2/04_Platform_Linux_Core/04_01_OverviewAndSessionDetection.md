# OverviewAndSessionDetection — Tổng quan `FShot.Platform.Linux` & Nhận diện Môi trường

> Cụm tài liệu `04_`, `05_` và `06_` thiết kế chi tiết project `FShot.Platform.Linux` (`net8.0`), hiện thực hóa toàn bộ hợp đồng `FShot.Platform.Abstractions` trên hệ sinh thái Linux Desktop.

---

## 1. Kiến trúc Phân lớp Nội bộ của `FShot.Platform.Linux`

Trên Linux, một nửa số dịch vụ nền tảng là **chung cho mọi phiên làm việc** (tuân theo chuẩn FreeDesktop / POSIX), nửa còn lại **phụ thuộc vào Display Server (X11 hay Wayland)**:

```mermaid
flowchart TD
    Factory["LinuxPlatformServicesFactory"]
    Detector["LinuxSessionDetector\n(Session Type, Desktop Env, Sandbox)"]

    subgraph Shared ["Tầng Linux Cơ sở (Dùng chung cho cả X11 & Wayland)"]
        Paths["LinuxPlatformPaths (XDG)"]
        Pkg["LinuxPackageInfo (Flatpak / AppImage / Native)"]
        IPC["UnixSocketSingleInstanceService"]
        Start["LinuxStartupService (.desktop / Background Portal)"]
        Notif["DbusNotificationService (+ UI Fallback)"]
        Exp["LinuxFileExplorerService (FileManager1 / xdg-open)"]
        Clip["LinuxClipboardService (Avalonia + wl-copy / xclip)"]
    end

    subgraph DisplaySpecific ["Tầng Phụ thuộc Display Server"]
        X11["X11 Backend\n- X11CaptureService (XShm / XGetImage)\n- X11ScreenEnumerator (XRandR)\n- X11GlobalHotkeyService (XGrabKey)\n- X11OverlayPositioner"]
        Wayland["Wayland Backend\n- WaylandPortalCaptureService (Screenshot Portal / grim)\n- WaylandScreenEnumerator (Avalonia Screens)\n- WaylandPortalHotkeyService (GlobalShortcuts + CLI)\n- WaylandMultiMonitorCoordinator"]
    end

    Factory --> Detector
    Factory --> Shared
    Detector -- "X11" --> X11
    Detector -- "Wayland" --> Wayland
```

---

## 2. Thiết kế Bộ Nhận diện Môi trường (`LinuxSessionDetector`)

Ngay khi khởi động, `LinuxSessionDetector` thu thập một bản chụp bất biến `LinuxEnvironmentInfo` từ biến môi trường và filesystem:

### 2.1 Xác định Display Server (`LinuxDisplayServer`)
Thuật toán ưu tiên tuần tự:
1. Kiểm tra `WAYLAND_DISPLAY` (không rỗng) **hoặc** `XDG_SESSION_TYPE` bằng `"wayland"` (không phân biệt hoa thường) → **`Wayland`**.
   - *Lưu ý quan trọng về XWayland:* Trên một phiên Wayland hiện đại, biến `DISPLAY` (ví dụ `:0`) thường **vẫn tồn tại** để chạy các ứng dụng XWayland cũ. Do đó **bắt buộc phải kiểm tra `WAYLAND_DISPLAY` / `XDG_SESSION_TYPE=wayland` trước `DISPLAY`**, nếu không ứng dụng sẽ nhận nhầm Wayland thành X11 và gọi `XGetImage` chỉ chụp được màn hình đen!
2. Nếu không phải Wayland và `DISPLAY` không rỗng → **`X11`**.
3. Nếu cả hai đều rỗng → **`Headless`** (chỉ chạy được các lệnh CLI không đồ họa như `--version`, `--help`, kiểm tra/xuất config hoặc chạy unit test).

### 2.2 Xác định Desktop Environment (`DesktopEnvironmentKind`)
Đọc `XDG_CURRENT_DESKTOP` và `DESKTOP_SESSION` (có thể chứa danh sách phân tách bằng dấu `:`, ví dụ `"ubuntu:GNOME"`):
- `Gnome` (GNOME, Ubuntu, Budgie, Pantheon)
- `KdePlasma` (KDE)
- `Wlroots` (Hyprland, Sway, River, Wayfire)
- `Cosmic` (COSMIC Epoch)
- `TraditionalX11` (XFCE, Cinnamon, MATE, LXQt, i3, bspwm)
- `Unknown`

Thông tin này được dùng để:
- Đưa ra thông điệp hướng dẫn gán phím tắt chính xác trong `SettingsWindow` trên Wayland.
- Quyết định thứ tự fallback capture (ví dụ chỉ thử fallback `grim` khi `DesktopEnvironmentKind = Wlroots`).

### 2.3 Xác định Môi trường Đóng gói (`PackagingKind`)
1. Tồn tại file `/.flatpak-info` hoặc biến `FLATPAK_ID` không rỗng → **`LinuxFlatpak`** (`IsSandboxed = true`).
2. Biến môi trường `APPIMAGE` và `APPDIR` không rỗng → **`LinuxAppImage`** (`IsSandboxed = false`, đường dẫn thực thi thực tế để ghi vào autostart là giá trị của `$APPIMAGE`, **không phải** đường dẫn tạm `/tmp/.mount_FShotXXXX/...` sẽ biến mất sau khi đóng app!).
3. Nằm dưới `/usr/bin`, `/usr/lib`, `/opt` → **`LinuxSystemPackage`**.
4. Còn lại → **`Unpackaged`** (bản dev / tar.gz portable).

---

## 3. Phụ thuộc Thư viện của `FShot.Platform.Linux.fsproj`

- **TargetFramework:** `net8.0`
- **PackageReferences:**
  - **`Tmds.DBus.Protocol`** (phiên bản 0.21.x+): Thư viện giao tiếp D-Bus thế hệ mới trên .NET, thuần managed socket, hiệu năng cao, không dùng `Reflection.Emit` động (tương thích Trimming/NativeAOT về sau), thay thế cho `Tmds.DBus` thế hệ cũ.
  - **`Avalonia`** (`12.1.2`): Truy xuất `Screens`, `TopLevel.Clipboard`, `X11PlatformOptions`.
  - **`SkiaSharp`** (`4.152.0`): Giải mã nhanh file PNG tạm trả về từ `xdg-desktop-portal` sang mảng pixel `CaptureResult`.
- **Native Interop (P/Invoke động, chỉ nạp khi `DisplayServer = X11`):**
  - `libX11.so.6`, `libXrandr.so.2`, `libXext.so.6`, `libc.so.6` (cho `shmget`/`shmat`/`shmdt` nếu dùng `XShm`). Không bao giờ nạp các thư viện X11 này khi chạy thuần Wayland không có XWayland.
