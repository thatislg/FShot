# WaylandOverlayAndShortcuts — Điều phối Overlay Đa màn hình & Phím tắt trên Wayland

> Tài liệu này thiết kế `WaylandMultiMonitorCoordinator` cho trải nghiệm chọn vùng chụp mượt mà trên Wayland và chiến lược phím tắt kép (`GlobalShortcuts` Portal + CLI/D-Bus).

---

## 1. Điều phối Overlay Đa màn hình trên Wayland (`WaylandMultiMonitorCoordinator`)

Vì giao thức Wayland (`xdg-shell`) không cho phép một cửa sổ đơn lẻ tự đặt tọa độ phủ qua nhiều màn hình:

### 1.1 Trường hợp Máy có 1 Màn hình (Phổ biến nhất trên Laptop)
- Mở đúng **1 cửa sổ `CaptureOverlayWindow`** với `WindowState = WindowState.FullScreen`.
- Trên Wayland, cửa sổ `FullScreen` tự động che phủ lên trên cả thanh Top Bar của GNOME và Panel của KDE Plasma, mang lại trải nghiệm thị giác giống hệt Windows và X11!

### 1.2 Trường hợp Máy có Nhiều Màn hình (N >= 2)
1. **Bước Freeze-Frame Đồng bộ:** Gọi `WaylandPortalCaptureService.CaptureVirtualScreenAsync()` lấy ảnh toàn bộ hệ thống trước tiên, rồi dùng `WaylandScreenSliceMapper` tách ra `N` đối tượng `CaptureResult` tương ứng với `N` màn hình.
2. **Mở N Cửa sổ Fullscreen:**
   - Với mỗi màn hình `s_i`, khởi tạo một `CaptureOverlayWindow` gắn gợi ý vị trí màn hình đích và bật `WindowState.FullScreen`.
3. **Đồng bộ Trạng thái Giữa Các Cửa sổ (`OverlayCoordinatorSession`):**
   - Ban đầu, tất cả `N` cửa sổ đều ở trạng thái `Idle` (hiển thị ảnh chụp màn hình đó kèm lớp phủ mờ dimming và con trỏ chữ thập).
   - Ngay khi người dùng nhấn chuột (`PointerPressed`) trên cửa sổ `k`:
     - Cửa sổ `k` được đánh dấu là `ActiveSurface` và chuyển sang trạng thái `Selecting` → `Selected` / `Annotating` (hiển thị khung chọn, toolbar công cụ vẽ).
     - Nếu người dùng nhấn chuột sang một cửa sổ khác `m ≠ k` khi chưa vẽ chú thích nào (hoặc nhấn chuột phải hủy chọn), quyền `ActiveSurface` chuyển sang cửa sổ `m` và cửa sổ `k` quay về trạng thái phủ mờ `Idle`.
   - Bấm `Esc` hoặc hoàn tất hành động xuất ảnh (`Copy`, `Save`, `Pin`) trên bất kỳ cửa sổ nào sẽ kích hoạt `SessionCompleted`, đóng đồng loạt toàn bộ `N` cửa sổ ngay lập tức.

---

## 2. Chiến lược Phím tắt Kép trên Wayland

Trên Wayland, khả năng đăng ký phím tắt toàn cục phụ thuộc vào từng Desktop Environment. Để F-Shot hoạt động tốt trên **mọi** distro Wayland, hệ thống kết hợp 2 cơ chế song song:

### 2.1 Cơ chế 1: XDG GlobalShortcuts Portal (`WaylandPortalHotkeyService`)
- Giao tiếp với **`org.freedesktop.portal.GlobalShortcuts`** (hỗ trợ trên KDE Plasma 5.27+/6, Hyprland, và GNOME 47+/48+):
  1. Gọi `CreateSession` tạo phiên lắng nghe phím tắt cho daemon.
  2. Gọi `BindShortcuts` đăng ký 3 định danh hành động cố định:
     - `"capture-gui"` (mô tả đã dịch theo ngôn ngữ UI, gợi ý `preferred_trigger = "Print"` hoặc theo `config.json`).
     - `"capture-fullscreen"`
     - `"capture-cursor-screen"`
  3. Lắng nghe tín hiệu D-Bus **`Activated(session_handle, shortcut_id, timestamp, options)`** → kích hoạt ngay `onTriggered(HotkeyAction)` trên UI thread!

### 2.2 Cơ chế 2: Kích hoạt Tức thì qua CLI / D-Bus (Chuẩn Phổ quát 100% Distro)
Trên các phiên bản GNOME Wayland cũ hơn chưa bật `GlobalShortcuts` hoặc người dùng tiling WM quản lý phím tắt trong `hyprland.conf` / `~/.config/sway/config`:
1. **Qua CLI + Unix Socket IPC (`04_03`):**
   - Người dùng gán phím `Print` trong cài đặt hệ thống tới lệnh `fshot gui` (hoặc `flatpak run org.fshot.FShot gui`).
   - Tiến trình CLI siêu nhẹ chuyển lệnh qua `fshot.sock` sang daemon đang chạy sẵn → mở overlay tức thì mà không tốn thời gian nạp lại Avalonia / SkiaSharp.
2. **Qua D-Bus Service Chính danh `org.fshot.FShot` (Tùy chọn Mở rộng Chuẩn Linux):**
   - Daemon F-Shot đăng ký tên bus **`org.fshot.FShot`** tại `/org/fshot/FShot` với các method `GuiCapture()`, `FullScreenCapture()`, `OpenConfig()`, `OpenLauncher()`.
   - Cho phép tích hợp với D-Bus Activation của hệ thống (`org.fshot.FShot.service`): ngay cả khi daemon chưa chạy, hệ điều hành cũng tự động đánh thức daemon F-Shot khi nhận lời gọi D-Bus!
