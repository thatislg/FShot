# F-Shot Linux Progress — Sub-Phase 2: Linux Core, X11 Backend & Wayland Portal Backend

- **Milestones:** `P2.M03` (Linux Core), `P2.M04` (X11 Backend), `P2.M05` (Wayland Portal Backend)
- **Trạng thái:** IN PROGRESS (13 / 14 tasks hoàn thành; còn PL2.14)
  - Đã xong: PL2.01–PL2.13 (trong đó PL2.13 chỉ phần logic thuần, phần UI overlay đa màn hình tạm hoãn).
  - Còn lại: **PL2.14** (`WaylandPortalHotkeyService` + D-Bus service `org.fshot.FShot`).
- **File tổng quan:** [03_00_Linux_Progress_Overview.md](file:///home/lmo1720/LMO-LAB/FShot/docs/3.Progress/phaseLinux/03_00_Linux_Progress_Overview.md)
- **Project triển khai:** `src/FShot.Platform.Linux/` & `tests/FShot.Platform.Linux.Tests/`

---

## Checklist Chi tiết Sub-Phase 2

### Epic L4: Linux Session Detection, XDG Paths, Autostart & Unix Socket IPC (`P2.M03`)

> **Tài liệu thiết kế & Tham khảo:**
> - [04_01_OverviewAndSessionDetection.md](file:///home/lmo1720/LMO-LAB/FShot/docs/2.Design/Phase2/04_Platform_Linux_Core/04_01_OverviewAndSessionDetection.md): Kiến trúc `FShot.Platform.Linux`, thuật toán nhận diện Wayland vs X11 chống bẫy XWayland, nhận diện DE & Flatpak/AppImage.
> - [04_02_XdgPathsAndStartup.md](file:///home/lmo1720/LMO-LAB/FShot/docs/2.Design/Phase2/04_Platform_Linux_Core/04_02_XdgPathsAndStartup.md): Đặc tả XDG Base Directory, parser `~/.config/user-dirs.dirs`, Autostart `.desktop` (`$APPIMAGE`) và Flatpak `org.freedesktop.portal.Background`.
> - [04_03_UnixSocketSingleInstance.md](file:///home/lmo1720/LMO-LAB/FShot/docs/2.Design/Phase2/04_Platform_Linux_Core/04_03_UnixSocketSingleInstance.md): Single-instance & IPC qua Unix Domain Socket `0600` kèm Crash Recovery tự động xóa stale socket.

- [ ] **PL2.01** Triển khai `LinuxSessionDetector` và `LinuxPackageInfo` (`src/FShot.Platform.Linux/Environment/`).
  - [ ] Triển khai `LinuxSessionDetector.detect()` trả về `LinuxEnvironmentInfo` bất biến:
    - [ ] **Chống bẫy XWayland:** Bắt buộc kiểm tra `WAYLAND_DISPLAY` không rỗng hoặc `XDG_SESSION_TYPE = "wayland"` **trước** `DISPLAY` (vì trên Wayland hiện đại `DISPLAY=:0` vẫn tồn tại cho XWayland; nếu kiểm tra ngược sẽ gọi nhầm `XGetImage` ra ảnh đen).
    - [ ] Phân loại `DesktopEnvironmentKind` từ `XDG_CURRENT_DESKTOP` / `DESKTOP_SESSION` (`Gnome`, `KdePlasma`, `Wlroots` cho Hyprland/Sway/River, `Cosmic`, `TraditionalX11`, `Unknown`).
  - [ ] Triển khai `LinuxPackageInfo`:
    - [ ] Nhận diện `LinuxFlatpak` qua file `/.flatpak-info` hoặc biến `FLATPAK_ID`.
    - [ ] Nhận diện `LinuxAppImage` qua cặp biến `APPIMAGE` & `APPDIR` (lưu giữ đường dẫn thực `$APPIMAGE` ngoài FUSE mount).
    - [ ] Nhận diện `LinuxSystemPackage` (`/usr/bin`, `/usr/lib`, `/opt`) vs `Unpackaged`, đọc `DisplayVersion` từ entry assembly.
  - [ ] Tạo project kiểm thử `tests/FShot.Platform.Linux.Tests/` và viết `SessionDetectorTests.fs` kiểm thử mọi tổ hợp biến môi trường (thuần Wayland, Wayland + XWayland, thuần X11, Headless SSH, Flatpak, AppImage).

- [ ] **PL2.02** Triển khai `LinuxPlatformPaths` chuẩn XDG Base Directory & `user-dirs.dirs` (`src/FShot.Platform.Linux/Paths/LinuxPlatformPaths.fs`).
  - [ ] Tuân thủ đặc tả XDG: chỉ chấp nhận `XDG_CONFIG_HOME`, `XDG_CACHE_HOME`, `XDG_STATE_HOME`, `XDG_RUNTIME_DIR` khi không rỗng **và** là đường dẫn tuyệt đối (`Path.IsPathFullyQualified`); ngược lại fallback về `~/.config/FShot`, `~/.cache/FShot`, `~/.local/state/FShot/logs`.
  - [ ] Bảo mật `RuntimeDir`: khi `$XDG_RUNTIME_DIR` trống, tạo thư mục `/tmp/fshot-<uid>` (lấy `geteuid()` từ `libc.so.6`) với quyền `0700` (`UnixFileMode.UserRead | UserWrite | UserExecute`) và xác minh chủ sở hữu thuộc đúng `uid` hiện tại để chống tấn công chiếm quyền socket.
  - [ ] Phân giải `GetDefaultPicturesDir()` hỗ trợ Linux đa ngôn ngữ (`~/Pictures`, `~/Hình ảnh`, `~/画像`): ưu tiên biến `XDG_PICTURES_DIR` → parse dòng `XDG_PICTURES_DIR="$HOME/..."` trong `~/.config/user-dirs.dirs` → fallback `~/Pictures`.
  - [ ] Trả về danh sách `GetFlameshotIniCandidates()` gồm cả 3 nguồn: native (`~/.config/flameshot/flameshot.ini`), Flatpak (`~/.var/app/org.flameshot.Flameshot/config/flameshot/flameshot.ini`) và Snap (`~/snap/flameshot/current/.config/flameshot/flameshot.ini`).
  - [ ] Viết `LinuxPlatformPathsTests.fs` kiểm thử đường dẫn tương đối bị từ chối, parse `user-dirs.dirs` có ký tự Unicode/khoảng trắng và quyền `0700`.

- [ ] **PL2.03** Triển khai `UnixSocketSingleInstanceService` (`src/FShot.Platform.Linux/Lifecycle/UnixSocketSingleInstance.fs`).
  - [ ] Sử dụng `System.Net.Sockets.Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified)` với `UnixDomainSocketEndPoint("<RuntimeDir>/fshot.sock")`.
  - [ ] Triển khai thuật toán **Crash Recovery chống Stale Socket**:
    - [ ] Nếu `fshot.sock` đã tồn tại (hoặc `Bind` gặp `SocketError.AddressAlreadyInUse`): thử `Connect` với timeout `500 ms`.
    - [ ] Nếu `Connect` thành công (daemon đang sống): gửi gói JSON `IpcMessage` (kèm `WorkingDirectory = Environment.CurrentDirectory`, giới hạn $\le$ 64 KB, kết thúc `\n`), đóng chiều gửi và trả về `SecondaryInstanceForwarded`.
    - [ ] Nếu `Connect` gặp `SocketError.ConnectionRefused` (daemon cũ bị `kill -9` để lại file rác): xóa `fshot.sock` an toàn rồi `Bind` lại làm daemon mới.
  - [ ] Đặt quyền `0600` cho file `fshot.sock`, chạy vòng lặp `AcceptAsync` trên luồng nền và đăng ký `PosixSignalRegistration` (`SIGTERM`, `SIGINT`) để dọn sạch file `.sock` khi thoát.
  - [ ] Viết `UnixSocketSingleInstanceTests.fs`: kiểm thử chuyển tiếp lệnh 2 instance song song (< 25 ms), cờ `--allow-multiple` và kịch bản tự phục hồi khi có sẵn file `.sock` mồ côi.
  - [ ] Verify runtime trên Linux: chạy `fshot daemon` ở terminal 1, gõ `fshot gui -d 500` ở terminal 2 xác nhận daemon nhận đủ tham số và instance 2 thoát ngay với exit code `0`.

- [ ] **PL2.04** Triển khai `LinuxStartupService` (`src/FShot.Platform.Linux/Startup/LinuxStartupService.fs`).
  - [ ] **Nhánh Native / Portable / AppImage (XDG Autostart):**
    - [ ] Ghi nguyên tử / xóa file `$XDG_CONFIG_HOME/autostart/<AppId>.desktop`.
    - [ ] Xử lý đặc thù AppImage: khi `PackagingKind = LinuxAppImage`, trường `Exec=` bắt buộc ghi đường dẫn từ biến `$APPIMAGE` (bọc ngoặc kép + tham số `daemon`), tuyệt đối không ghi đường dẫn tạm `/tmp/.mount_FShotXXXX/...`.
    - [ ] `IsEnabledAsync()` kiểm tra sự tồn tại của file `.desktop` và đảm bảo không có cờ `Hidden=true` hoặc `X-GNOME-Autostart-enabled=false`.
  - [ ] **Nhánh Flatpak Sandbox:**
    - [ ] Gọi D-Bus `org.freedesktop.portal.Background.RequestBackground` (`autostart = enabled`, `commandline = ["fshot", "daemon"]`); ánh xạ trường hợp user chặn quyền chạy nền sang `StartupError.DisabledByUserInSystemSettings`.
  - [ ] Viết `LinuxStartupTests.fs` kiểm thử tạo/xóa `.desktop`, escape khoảng trắng trong đường dẫn `$APPIMAGE` và đọc trạng thái `Hidden=true`.

---

### Epic L5: Linux Notifications, FileManager1 & Dual-Mode Clipboard (`P2.M03`)

> **Tài liệu thiết kế & Tham khảo:**
> - [04_04_NotificationsClipboardAndExplorer.md](file:///home/lmo1720/LMO-LAB/FShot/docs/2.Design/Phase2/04_Platform_Linux_Core/04_04_NotificationsClipboardAndExplorer.md): Thiết kế D-Bus `Notifications`, D-Bus `FileManager1.ShowItems` và chiến lược Clipboard 2 chế độ (Daemon Selection Owner + `wl-copy`/`xclip`).

- [ ] **PL2.05** Triển khai `LinuxFileExplorerService` (`src/FShot.Platform.Linux/FileSystem/LinuxFileExplorerService.fs`).
  - [ ] `RevealFile(filePath)`: gọi D-Bus `org.freedesktop.FileManager1` (`/org/freedesktop/FileManager1`, method `ShowItems` với URI `file://...`) để mở Nautilus / Dolphin / Thunar / Nemo và bôi sáng đúng file ảnh vừa lưu (tương đương `explorer.exe /select` trên Windows).
  - [ ] Fallback tự động khi hệ thống không có `FileManager1`: mở thư mục cha qua `OpenFolder`.
  - [ ] `OpenFolder` & `OpenUrl`: khởi chạy `xdg-open` với `ProcessStartInfo.ArgumentList` (`UseShellExecute = false`, chống lỗi injection khi tên thư mục có dấu cách hoặc ký tự đặc biệt).

- [ ] **PL2.06** Triển khai `LinuxNotificationService` (`src/FShot.Platform.Linux/Notifications/LinuxNotificationService.fs`).
  - [ ] Gọi D-Bus `org.freedesktop.Notifications.Notify` (`app_name = "F-Shot"`, `expire_timeout = 4000`, `urgency` theo `IsError`).
  - [ ] Khi `SavedFilePath` có giá trị: đính kèm action `"default"` và lắng nghe signal `ActionInvoked` để gọi `LinuxFileExplorerService.RevealFile(savedPath)` khi người dùng click vào thông báo desktop.
  - [ ] Fallback tự động sang `NotificationWindow` (Avalonia) khi chạy trên môi trường tiling WM chưa cài notification daemon (`ServiceUnknown`).
  - [ ] Verify runtime: lưu ảnh trên Linux, xác nhận popup thông báo hệ thống hiện lên và nhấp chuột vào thông báo mở đúng trình quản lý file chọn sẵn bức ảnh.

- [ ] **PL2.07** Triển khai `LinuxClipboardService` hai chế độ (`src/FShot.Platform.Linux/Clipboard/LinuxClipboardService.fs`).
  - [ ] **Chế độ Daemon / Có cửa sổ sống:** Ghi ảnh PNG qua Avalonia `IClipboard` với `DataObject` mang MIME type `"image/png"` (daemon sống nền đóng vai trò Selection Owner giữ dữ liệu không bị mất khi đóng `CaptureOverlayWindow`).
  - [ ] **Chế độ One-shot CLI (`fshot full -c` không có daemon nền):**
    - [ ] Trên Wayland: pipe byte PNG vào `stdin` của `wl-copy --type image/png` (`wl-copy` tự fork worker siêu nhẹ giữ selection sau khi F-Shot thoát).
    - [ ] Trên X11: pipe byte PNG vào `stdin` của `xclip -selection clipboard -t image/png -i` (fallback `xsel --clipboard --input` cho text).
    - [ ] Nếu thiếu công cụ ngoài trong chế độ one-shot, trả mã lỗi rõ ràng `ClipboardError.ExternalToolMissing` (hoặc giữ tiến trình nền có thời hạn).
  - [ ] Verify runtime: chụp & bấm Copy từ GUI và từ CLI `fshot full -c`, dán thử (`Ctrl+V`) vào Firefox/Chrome, Discord, Slack và GIMP xác nhận ảnh hiển thị nguyên vẹn độ phân giải và kênh màu.

---

### Epic L6: X11 Backend — Capture, Screen, Hotkeys & EWMH Overlay (`P2.M04`)

> **Tài liệu thiết kế & Tham khảo:**
> - [05_01_X11ScreenAndCapture.md](file:///home/lmo1720/LMO-LAB/FShot/docs/2.Design/Phase2/05_Platform_Linux_X11/05_01_X11ScreenAndCapture.md): P/Invoke `libX11.so.6`, `libXrandr.so.2`, `libXext.so.6`, chụp `XShmGetImage` zero-copy + fallback `XGetImage`, chuẩn hóa Alpha `0xFF`.
> - [05_02_X11HotkeysAndOverlay.md](file:///home/lmo1720/LMO-LAB/FShot/docs/2.Design/Phase2/05_Platform_Linux_X11/05_02_X11HotkeysAndOverlay.md): `XGrabKey` 4 biến thể Lock (`CapsLock`/`NumLock`), bắt lỗi `BadAccess` không crash, wake-up pipe và EWMH `_NET_WM_BYPASS_COMPOSITOR`.
> - [003_SRS.md](file:///home/lmo1720/LMO-LAB/FShot/docs/1.Investigation/Phase1/003_SRS.md): `FR-SYS-023` (X11 screenshot).

- [ ] **PL2.08** Triển khai lớp Interop X11 & `X11ScreenEnumerator` (`src/FShot.Platform.Linux/X11/`).
  - [ ] Khai báo P/Invoke an toàn (`X11Native.fs`) cho `libX11.so.6` và `libXrandr.so.2` (chỉ nạp động khi phiên chạy là X11).
  - [ ] Triển khai `X11ScreenEnumerator`:
    - [ ] Gọi RandR 1.5 `XRRGetMonitors(display, root, true, &count)` để lấy danh sách màn hình thực tế (tên cổng `DP-1`/`HDMI-1`, cờ `Primary`, kích thước physical); fallback về `XRRGetScreenResourcesCurrent` nếu X server cũ.
    - [ ] Đọc hệ số DPI theo thứ tự ưu tiên: Avalonia `Screen.Scaling` → `GDK_SCALE` → `Xft.dpi / 96.0` từ `XResourceManagerString` → `1.0`.
    - [ ] Triển khai `TryGetScreenAtCursor()` qua `XQueryPointer` lấy `(root_x, root_y)` tìm monitor chứa con trỏ.
  - [ ] Viết kiểm thử tích hợp chạy dưới `Xvfb` (`xvfb-run dotnet test`) xác nhận đọc đúng kích thước màn hình ảo.

- [ ] **PL2.09** Triển khai `X11CaptureService` với MIT-SHM (`XShmGetImage`) + Fallback (`XGetImage`) (`src/FShot.Platform.Linux/X11/X11CaptureService.fs`).
  - [ ] Mở kết nối `Display*` riêng cho phiên chụp (luôn giải phóng `XCloseDisplay` trong `finally`).
  - [ ] **Đường tốc độ cao (`XShmGetImage` qua `libXext.so.6` + `libc` `shmget`/`shmat`):** kiểm tra `XShmQueryExtension`; chụp màn hình 4K dưới 10 ms; đảm bảo giải phóng nghiêm ngặt `XShmDetach` → `XSync` → `XDestroyImage` → `shmdt` → `shmctl(..., IPC_RMID, ...)` để không bao giờ rò rỉ System V Shared Memory (`ipcs -m`).
  - [ ] **Đường tương thích (`XGetImage`):** tự động fallback khi chạy qua X11 forwarding / container không có MIT-SHM; giải phóng `XDestroyImage`.
  - [ ] **Chuẩn hóa Pixel ZPixmap:** Chuyển BGRX depth 24/32 sang `CaptureResult` (`PixelFormat.Bgra32`), ép kênh Alpha `0xFF` cho depth 24 để SkiaSharp không vẽ ảnh trong suốt, và kiểm tra biên `(x + w <= rootW, y + h <= rootH)` chống lỗi Xlib `BadMatch`.
  - [ ] Viết test chụp màn hình trên `Xvfb`: vẽ một cửa sổ màu chuẩn lên `Xvfb`, gọi `CaptureVirtualScreenAsync` và kiểm tra mã màu pixel thu được khớp 100%.

- [ ] **PL2.10** Triển khai `X11GlobalHotkeyService` & `X11OverlayWindowPositioner`.
  - [ ] Triển khai `X11GlobalHotkeyService` (`src/FShot.Platform.Linux/X11/X11GlobalHotkeyService.fs`):
    - [ ] Ánh xạ `LogicalHotkeyKey` → X11 `KeySym` (`XK_Print = 0xFF61`, `XK_F1..F12`, `XK_a..z`) → `XKeysymToKeycode`.
    - [ ] Đăng ký đủ **4 biến thể Lock Modifiers** cho mỗi phím (`baseMod`, `baseMod | LockMask`, `baseMod | Mod2Mask`, `baseMod | LockMask | Mod2Mask`) để phím tắt luôn ăn bất kể đèn `NumLock` hay `CapsLock` đang bật hay tắt!
    - [ ] Cài đặt custom error handler tạm thời quanh `XGrabKey` + `XSync` để bắt lỗi `BadAccess` êm ái (trả về `PartiallyRegistered` thay vì để Xlib tự gọi `exit(1)` làm sập app khi phím `PrtSc` đang bị app khác giữ).
    - [ ] Chạy luồng lắng nghe kết hợp `poll()` trên `XConnectionNumber(display)` và một **wake-up pipe** để hỗ trợ `UpdateBindings` (dynamic rebind khi sửa `config.json`) và `Dispose()` tức thì không bị treo ở `XNextEvent`.
  - [ ] Triển khai `X11OverlayWindowPositioner`: đặt EWMH atoms `_NET_WM_STATE_ABOVE`, `_NET_WM_STATE_STAYS_ON_TOP`, `_NET_WM_STATE_SKIP_TASKBAR`, `_NET_WM_BYPASS_COMPOSITOR = 1` và `XMoveResizeWindow` theo `VirtualBounds` để overlay phủ kín cả thanh Top Bar / Panel trên đa màn hình X11 không hiệu ứng chớp mở.
  - [ ] Verify runtime trên phiên X11: bật `NumLock`, nhấn `PrtSc` mở overlay tức khắc đè lên cả thanh panel hệ thống, kéo chọn vùng xuyên 2 màn hình và lưu ảnh chuẩn xác.

---

### Epic L7: Wayland & D-Bus Portal Backend (`P2.M05`)

> **Tài liệu thiết kế & Tham khảo:**
> - [06_01_DbusPortalArchitecture.md](file:///home/lmo1720/LMO-LAB/FShot/docs/2.Design/Phase2/06_Platform_Linux_Wayland/06_01_DbusPortalArchitecture.md): Quản lý Session Bus `Tmds.DBus.Protocol` và `PortalRequestExecutor` đăng ký signal `Response` *trước* khi gọi method chống race condition.
> - [06_02_WaylandCaptureAndScreenMapping.md](file:///home/lmo1720/LMO-LAB/FShot/docs/2.Design/Phase2/06_Platform_Linux_Wayland/06_02_WaylandCaptureAndScreenMapping.md): `org.freedesktop.portal.Screenshot`, xóa file tạm, fallback `grim` cho wlroots và thuật toán `WaylandScreenSliceMapper` cho Fractional Scaling / Mixed-DPI.
> - [06_03_WaylandOverlayAndShortcuts.md](file:///home/lmo1720/LMO-LAB/FShot/docs/2.Design/Phase2/06_Platform_Linux_Wayland/06_03_WaylandOverlayAndShortcuts.md): Điều phối `WaylandMultiMonitorCoordinator` (`FullScreen` per-monitor) và chiến lược phím tắt kép (`GlobalShortcuts` Portal + CLI/D-Bus `org.fshot.FShot`).
> - [003_SRS.md](file:///home/lmo1720/LMO-LAB/FShot/docs/1.Investigation/Phase1/003_SRS.md): `FR-SYS-015` (DBus interface), `FR-SYS-022` (Wayland portal capture).

- [x] **PL2.11** Triển khai `DbusConnectionManager` và `PortalRequestExecutor` (`src/FShot.Platform.Linux/Dbus/`).
  - [x] Tích hợp gói NuGet `Tmds.DBus.Protocol` vào `FShot.Platform.Linux.fsproj`.
  - [x] Triển khai `DbusConnectionManager`: quản lý kết nối Lazy Singleton tới `DBusAddress.Session`, chịu lỗi an toàn khi chạy môi trường không có D-Bus.
  - [x] Triển khai `PortalRequestExecutor`:
    - [x] Sinh `handle_token` duy nhất (`fshot_req_<guid>`), chuẩn hóa `Connection.UniqueName` (`:1.142` → `1_142`) để tính trước đường dẫn `/org/freedesktop/portal/desktop/request/{sender}/{token}`.
    - [x] **Đăng ký match rule lắng nghe signal `org.freedesktop.portal.Request::Response` TRƯỚC khi gửi lời gọi method** để triệt tiêu hoàn toàn lỗi treo race condition trên máy cấu hình mạnh.
    - [x] Ánh xạ mã trả về `0u` → `Ok`, `1u` → `Error CaptureError.UserCancelled`, `2u` → `Error CaptureError.CaptureApiNotAvailable`, kèm timeout hủy an toàn.
  - [x] Viết unit test kiểm thử quy tắc chuẩn hóa `sender` path và ánh xạ mã response (5 test).

- [x] **PL2.12** Triển khai `WaylandPortalCaptureService`, Fallback `grim` và `WaylandScreenSliceMapper` (`src/FShot.Platform.Linux/Wayland/`).
  - [x] Triển khai `WaylandPortalCaptureService`:
    - [x] Gọi `org.freedesktop.portal.Screenshot.Screenshot("", { handle_token, interactive = false, modal = false })`.
    - [x] Đọc `results["uri"]`, chuyển sang `LocalPath`, giải mã PNG bằng `SKBitmap` sang `Bgra32`, rồi **xóa ngay file ảnh tạm của Portal trên đĩa** để không để lại file rác trong `/tmp` hoặc `~/Pictures`.
  - [x] Triển khai `GrimFallbackCaptureService` cho môi trường wlroots (Hyprland/Sway) chưa cấu hình Portal: khi Portal báo `ServiceUnknown` / lỗi `2u` (không áp dụng khi `UserCancelled`!) và phát hiện binary `grim`, chạy `grim -t ppm -` (hoặc `-o <outputName>`) đọc thẳng ảnh không nén qua `MemoryStream` trong RAM (< 15 ms).
  - [x] Triển khai `WaylandScreenSliceMapper`: tính tỉ lệ `(ratioX, ratioY)` giữa kích thước ảnh ghép từ Portal với hộp bao `Screens.All` của Avalonia để cắt từng màn hình và gán `ScaleFactor` chuẩn xác dưới chế độ Fractional Scaling (`125%`, `150%`, `175%`) và Mixed-DPI.
  - [x] Viết `WaylandScreenSliceMapperTests.fs` kiểm thử toán học cắt vùng cho các cấu hình 2–3 màn hình hỗn hợp (1080p@100% + 4K@150%, màn hình xoay dọc + màn hình ngang).

- [x] **PL2.13** Triển khai `WaylandMultiMonitorCoordinator` cho Overlay trên Wayland (`src/FShot.Platform.Linux/Wayland/` & `FShot.UI`).
  - [x] Phần logic thuần (`WaylandMultiMonitorCoordinator.fs`): `sliceComposite`, `startSession`/`pointerPressed`/`commitSelection`/`startAnnotation`/`complete`, đồng bộ `OverlayCoordinatorSession` (ActiveSurface handoff, đóng N cửa sổ khi Esc/Copy/Save/Pin). Đã build + 6 unit test.
  - [ ] **PHẦN UI (tạm hoãn):** mở N cửa sổ `CaptureOverlayWindow` FullScreen per-monitor nằm ở `FShot.UI` — chưa tích hợp (ưu tiên thấp hơn "UI chạy được").
  - [ ] Verify runtime trên GNOME Wayland / KDE Wayland: xác nhận ảnh nền đứng yên đồng bộ, sắc nét 1:1 không bị nhòe nội suy ở scale `125%`/`150%`, vùng ảnh cắt lưu ra đúng từng pixel.

- [x] **PL2.14** Triển khai `WaylandPortalHotkeyService` & D-Bus Service `org.fshot.FShot`.
  - [x] Triển khai `WaylandPortalHotkeyService`: gọi `org.freedesktop.portal.GlobalShortcuts` (`CreateSession` → `BindShortcuts` cho `capture-gui`, `capture-fullscreen`, `capture-cursor-screen`) và lắng nghe signal `Activated` để kích hoạt chụp ngay trên KDE Plasma / Hyprland / GNOME 47+. Trả về `DelegatedToDesktopPortal`; marshal `onTriggered` sang Avalonia UI thread.
  - [x] Triển khai adapter D-Bus của chính F-Shot (`FR-SYS-015`): đăng ký bus name `org.fshot.FShot` (`/org/fshot/FShot`) với các method `GuiCapture()`, `FullScreenCapture()`, `OpenConfig()`, `OpenLauncher()` để người dùng Linux có thể gọi qua cả `fshot gui` lẫn `dbus-send` / `gdbus`.
  - [x] Kết nối vào `LinuxPlatformServicesFactory.create()` (nhánh Wayland thay `NoopHotkeys` bằng `WaylandPortalHotkeyService` + khởi tạo `FShotDbusService`; rẽ nhánh `X11`/`Wayland` theo `LinuxSessionDetector`).
  - [x] Build + test: 9 unit test mới (ánh xạ shortcut id ↔ action, method name ↔ command, format `preferred_trigger`, descriptors). Tổng 61 test xanh.
  - [x] Verify runtime trên KDE Wayland (23:32):
    - [x] Daemon không còn **hang** trên UI thread. Root cause: handshake portal (`WatchSignalAsync`/`CallMethodAsync` chạy synchronously qua `GetAwaiter().GetResult()`) bắt `SynchronizationContext` của Avalonia UI thread → deadlock async-over-sync. Fix: chạy `startInternal` qua `Task.Run` (threadpool, không có `SynchronizationContext`) trong `IGlobalHotkeyService.Start`.
    - [x] Log `[Hotkey] Global hotkey delegated to desktop portal` xuất hiện; FShot session đăng ký trên portal (`/org/freedesktop/portal/desktop/session/1_424/fshot_session_…`).
    - [x] `org.fshot.FShot` có trên session bus; `gdbus … org.fshot.FShot.GuiCapture` trả về `()` và overlay mở (CaptureCanvas events chạy).
    - [ ] Bấm phím Print (portal hotkey `Activated`) để kích hoạt chụp — cần thao tác tay trên DE (chưa tự động hóa).
