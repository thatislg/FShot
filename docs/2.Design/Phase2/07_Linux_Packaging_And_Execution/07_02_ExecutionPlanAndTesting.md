# ExecutionPlanAndTesting — Lộ trình Thực thi Tuần tự & Chiến lược Kiểm thử Phase 2

> Tài liệu này chuyển hóa toàn bộ các thiết kế trong `Phase2/01_*` → `07_*` thành kế hoạch triển khai từng mốc (Milestones) có thể thực thi và kiểm chứng độc lập, không gây gián đoạn nhánh code ổn định hiện tại.

---

## 1. Thứ tự Thực thi Từng Mốc (Implementation Milestones)

```mermaid
flowchart LR
    M1["M1: Tách Abstractions\n& Common (net8.0)"] --> M2["M2: Gỡ Win32 khỏi UI\n& Build/Test xanh trên Linux"]
    M2 --> M3["M3: Hạ tầng Linux Core\n(XDG, Unix IPC, Clipboard)"]
    M3 --> M4["M4: Backend X11\n(Capture, Screen, Hotkey)"]
    M4 --> M5["M5: Backend Wayland\n(D-Bus Portal & Multi-Window)"]
    M5 --> M6["M6: Đóng gói AppImage,\n.deb & Flatpak/Flathub"]
```

### Milestone 1 (P2.M01) — Tầng Hợp đồng & Tầng Dùng chung
1. Thêm case `UserCancelled` vào `CaptureError` trong `FShot.Core`.
2. Tạo project `FShot.Platform.Abstractions` (`net8.0`): định nghĩa `ScreenInfo`, `IScreenEnumerator`, `IClipboardService`, `IGlobalHotkeyService`, `IPlatformPaths`, `IPackageInfo`, `ISingleInstanceService`, `IStartupService`, `INotificationService`, `IFileExplorerService`, `IOverlayWindowPositioner`, `PlatformCapabilities`, `PlatformServices`.
3. Tạo project `FShot.Platform.Common` (`net8.0`): chuyển `ConfigStore` (bổ sung lắng nghe sự kiện `Renamed`/`Created` cho Linux `inotify`), `FlameshotIniParser`, `FlameshotConfigMigrator`, `HotkeyParser` (mô hình phím logic trung gian), `TrayIconService`, `StubCaptureService`.
4. Cập nhật `FShot.Platform.Win32` thực thi các interface trong `Abstractions` (bọc các class Win32 hiện có bằng Adapter mỏng, giữ nguyên 100% hành vi trên Windows).

### Milestone 2 (P2.M02) — Multi-Targeting & Chạy Xanh `FShot.UI` + Tests trên Linux
1. Sửa `FShotLog.fs` để không ghi vào `AppContext.BaseDirectory` khi biến `TEMP` rỗng.
2. Tạo `FShot.Platform.Linux` khung ban đầu (với `StubCaptureService` và các service no-op an toàn).
3. Cập nhật `FShot.UI.fsproj` hỗ trợ build `net8.0` trên Linux và giữ nguyên `net8.0-windows10.0.19041.0` trên Windows; tạo `FShot.Linux.slnf`.
4. Refactor 11 file trong `src/FShot.UI` (theo bảng ánh xạ tại `03_02_CompositionRootAndUiDecoupling.md`) để gọi qua `App.Platform`.
5. **Tiêu chí hoàn thành M2:** Lệnh `dotnet test FShot.Linux.slnf` chạy **XANH 100%** ngay trên máy Linux; mở được `LauncherWindow`, `SettingsWindow`, `AboutWindow` và `CaptureOverlayWindow` (với ảnh stub) trên Linux!

### Milestone 3 (P2.M03) — Hạ tầng Linux Cơ sở (Dùng chung X11 & Wayland)
1. Triển khai `LinuxSessionDetector` (ưu tiên kiểm tra Wayland trước X11 để tránh bẫy XWayland) và `LinuxPackageInfo`.
2. Triển khai `LinuxPlatformPaths` (XDG Base Directory + parser `user-dirs.dirs` cho `XDG_PICTURES_DIR`).
3. Triển khai `UnixSocketSingleInstanceService` (kèm cơ chế tự thu dọn stale socket sau crash và quyền `0600`).
4. Triển khai `LinuxStartupService` (`~/.config/autostart/*.desktop`, xử lý đúng `$APPIMAGE`), `LinuxFileExplorerService` (`FileManager1.ShowItems` + `xdg-open`), `LinuxNotificationService` (`org.freedesktop.Notifications` + fallback UI) và `LinuxClipboardService` (Avalonia + `wl-copy` / `xclip`).

### Milestone 4 (P2.M04) — Hoàn thiện Backend X11
1. Triển khai `X11ScreenEnumerator` (`libXrandr.so.2` + quy đổi DPI).
2. Triển khai `X11CaptureService` (`XShmGetImage` + fallback `XGetImage`, chuẩn hóa kênh Alpha `0xFF` cho ZPixmap depth 24, dọn dẹp chặt `shmdt`/`IPC_RMID`).
3. Triển khai `X11GlobalHotkeyService` (`XGrabKey` 4 tổ hợp Lock modifiers `CapsLock`/`NumLock`, custom X11 error handler bắt `BadAccess`, luồng `poll` + wake-up pipe).
4. Triển khai `X11OverlayWindowPositioner` (`_NET_WM_STATE_ABOVE`, `_NET_WM_BYPASS_COMPOSITOR`).

### Milestone 5 (P2.M05) — Hoàn thiện Backend Wayland
1. Triển khai `DbusConnectionManager` và `PortalRequestExecutor` (đăng ký signal `Response` *trước* khi gọi method Portal).
2. Triển khai `WaylandPortalCaptureService` (`org.freedesktop.portal.Screenshot`, xóa file URI tạm, fallback `grim` cho wlroots) và `WaylandScreenSliceMapper` (hỗ trợ Fractional Scaling / Mixed-DPI).
3. Triển khai `WaylandMultiMonitorCoordinator` (FullScreen per-monitor).
4. Triển khai `WaylandPortalHotkeyService` (`GlobalShortcuts` Portal) kết hợp hiển thị hướng dẫn gán phím `fshot gui` trong `SettingsWindow` và cập nhật fallback font CJK cho SkiaSharp.

### Milestone 6 (P2.M06) — Đóng gói, CI/CD & Phát hành Flathub
1. Cấu hình `WmClass` / Wayland `AppId`, tạo `<AppId>.desktop` và `<AppId>.metainfo.xml` (tận dụng nội dung `store/listing/` của Phase 1).
2. Viết script đóng gói `.AppImage`, `.deb` và Flatpak manifest.
3. Thiết lập GitHub Actions workflow tự động chạy `dotnet test` trên cả `ubuntu-latest` và `windows-latest`, xuất artifacts cài đặt Linux cho cả `x64` và `arm64`.

---

## 2. Chiến lược Kiểm thử Tự động & Thực tế

### 2.1 Unit & Headless Integration Tests (`FShot.Platform.Linux.Tests` mới)
- **XDG & Migration Tests:** Giả lập biến môi trường `XDG_CONFIG_HOME`, `user-dirs.dirs` tiếng Việt/Nhật và cấu trúc thư mục Flameshot Flatpak/Snap để test `LinuxPlatformPaths` và `FlameshotConfigMigrator`.
- **Unix Socket IPC Tests:** Kiểm thử đồng thời 2 instance gửi/nhận `IpcMessage`, và kiểm thử kịch bản tạo sẵn file `.sock` mồ côi không có listener để xác nhận cơ chế Crash Recovery tự xóa và bind lại thành công.
- **X11 Virtual Framebuffer Tests (`Xvfb` trên CI):** Chạy `xvfb-run` trên GitHub Actions `ubuntu-latest` để kiểm thử thực tế `X11CaptureService`, `X11ScreenEnumerator` và `X11GlobalHotkeyService` mà không cần màn hình vật lý!
- **Wayland Slice Math Tests:** Unit test thuần toán học cho `WaylandScreenSliceMapper` với các cấu hình màn hình kép lệch độ phân giải và lệch scale (`100%` + `150%`, màn dọc + màn ngang).

### 2.2 Ma trận Nghiệm thu Thủ công (Acceptance Matrix)

| Môi trường mục tiêu | Điểm kiểm tra trọng tâm |
| :--- | :--- |
| **Ubuntu 24.04 LTS (GNOME Wayland & X11)** | Portal Screenshot không treo, FullScreen che phủ Top Bar + Dock, Tray AppIndicator hoạt động, click thông báo mở Nautilus chọn đúng file ảnh. |
| **Fedora / Arch (KDE Plasma 6 Wayland)** | Fractional scaling `125%`/`150%` ảnh overlay sắc nét 1:1 không bị nhòe/lệch crop, `GlobalShortcuts` Portal bắt phím `PrtSc`. |
| **Hyprland / Sway (Wlroots Wayland)** | Chụp qua Portal hoặc fallback `grim`, gọi `fshot gui` từ keybind compositor mở overlay dưới 30 ms, copy ảnh bằng `wl-copy` dán được vào trình duyệt. |
| **Windows 10/11 (Regression Check)** | Build `FShot.Packaging.wapproj` tạo gói `.msixbundle` thành công, WGC capture + `WH_KEYBOARD_LL` `PrtSc` hoạt động không suy giảm so với bản Store v1.0.0. |
