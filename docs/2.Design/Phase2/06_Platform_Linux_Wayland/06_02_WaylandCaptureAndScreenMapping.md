# WaylandCaptureAndScreenMapping — Chụp Màn hình Portal & Đối chiếu Tọa độ Mixed-DPI

> Tài liệu này thiết kế `WaylandPortalCaptureService`, cơ chế fallback `grim` cho các compositor wlroots tối giản, và thuật toán ánh xạ giữa ảnh vật lý từ Portal với tọa độ màn hình Avalonia.

---

## 1. Thiết kế `WaylandPortalCaptureService`

### 1.1 Quy trình Gọi `org.freedesktop.portal.Screenshot`
1. Sử dụng `PortalRequestExecutor` gọi `org.freedesktop.portal.Screenshot.Screenshot`:
   - `parent_window`: `""` (chuỗi rỗng khi chụp từ daemon nền không có cửa sổ cha).
   - `options`:
     - `"handle_token"`: token sinh ngẫu nhiên.
     - `"interactive"`: `false` (yêu cầu chụp toàn màn hình ngay lập tức để F-Shot tự hiển thị overlay vùng chọn riêng của mình, thay vì mở giao diện chọn vùng của GNOME/KDE!).
     - `"modal"`: `false`.
2. Khi nhận `Response(0u, results)`:
   - Đọc trường `"uri"` (dạng `"file:///run/user/1000/doc/.../Screenshot_....png"` hoặc `file:///home/user/Pictures/...`).
   - Chuyển `Uri(uriString).LocalPath` thành đường dẫn file cục bộ.
   - Giải mã file PNG sang `SKBitmap` (định dạng đích `SKColorType.Bgra8888`), trích xuất mảng byte `Pixels`, `Width`, `Height`, `Stride`.
   - **Dọn dẹp File Tạm Thông minh:** Các bản cài `xdg-desktop-portal-gnome` / `kde` / `wlr` thường lưu file ảnh tạm vào `/tmp`, `$XDG_CACHE_HOME` hoặc `$XDG_RUNTIME_DIR`, nhưng một số phiên bản cũ có thể ghi vào `~/Pictures`. Để không làm rác đĩa người dùng: ngay sau khi đã nạp toàn bộ pixel vào RAM, **xóa ngay file tại `LocalPath`** (bọc trong `try ... with` phòng trường hợp portal mount read-only qua document portal trong Flatpak).

### 1.2 Cơ chế Dự phòng `grim` trên Compositor Wlroots (`GrimFallbackCaptureService`)
Trên các môi trường tiling Wayland tự dựng như Sway, Hyprland, River, đôi khi người dùng chưa cài hoặc cấu hình sai `xdg-desktop-portal-wlr` / `xdg-desktop-portal-hyprland`, khiến Portal trả lỗi `ServiceUnknown` hoặc mã lỗi `2`.
- Khi Portal thất bại (trừ trường hợp `UserCancelled`!), nếu phát hiện tiện ích `grim` có trong `PATH` (hỗ trợ giao thức `wlr-screencopy-unstable-v1`):
  - Chạy `grim -t ppm -` (xuất thẳng ảnh không nén PPM/PNG ra `stdout` vào `MemoryStream` trong RAM, không chạm đĩa cứng, tốc độ < 15 ms!).
  - Với `CaptureScreenAsync(screenIndex)`: truyền thêm tên output `-o <ScreenInfo.Name>` (ví dụ `grim -o DP-1 -t ppm -`).

---

## 2. Đối chiếu Tọa độ Màn hình & Fractional Scaling trên Wayland

Đây là bài toán tinh tế nhất để đảm bảo ảnh hiển thị trên `CaptureOverlayWindow` nét tuyệt đối 1:1 (không bị mờ nhòe do nội suy kép và không bị lệch vùng crop):

### 2.1 Bản chất Dữ liệu Ảnh từ Portal
- `org.freedesktop.portal.Screenshot` luôn trả về **một bức ảnh ghép duy nhất** bao phủ toàn bộ không gian các màn hình của compositor.
- Trong trường hợp **Mixed-DPI hoặc Fractional Scaling** (ví dụ Màn 1: `1920x1080` scale `1.0`; Màn 2 đặt bên phải: `3840x2160` scale `1.5` → kích thước logical của Màn 2 là `2560x1440`):
  - Tùy theo compositor (Mutter vs KWin vs wlroots), bức ảnh ghép từ Portal có kích thước tổng tính theo không gian compositor framebuffer (ví dụ `Width` khớp tổng physical hoặc tổng scaled framebuffer).

### 2.2 Thuật toán Ánh xạ Từng Màn hình (`WaylandScreenSliceMapper`)
Khi chuẩn bị dữ liệu cho màn hình thứ `i` (hoặc cắt `CaptureScreenAsync(i)` từ ảnh Portal):
1. Đọc danh sách `Screens.All` từ Avalonia để lấy `Bounds` (pixel theo hệ tọa độ Avalonia screen) và `Scaling` của từng màn hình, tính hộp bao tổng `totalBounds`.
2. So sánh tỉ lệ giữa kích thước ảnh thực tế của Portal `(imgW, imgH)` với `totalBounds`:
   - `ratioX = float imgW / float totalBounds.Width`
   - `ratioY = float imgH / float totalBounds.Height`
3. Vùng pixel thực tế trên ảnh Portal tương ứng với màn hình `i` được tính chính xác bằng:
   - `srcX = round((screen.Bounds.X - totalBounds.X) * ratioX)`
   - `srcY = round((screen.Bounds.Y - totalBounds.Y) * ratioY)`
   - `srcW = round(screen.Bounds.Width * ratioX)`
   - `srcH = round(screen.Bounds.Height * ratioY)`
4. Tạo `CaptureResult` riêng cho màn hình `i` với `ScaleFactor` thực tế `srcW / logicalWidth`. Nhờ đó, dù compositor ghép ảnh theo quy ước physical hay logical-scaled, hàm `CaptureResult.LogicalSelectionToPhysical` của `FShot.Core` luôn cắt trúng đích 100% đến từng pixel!
