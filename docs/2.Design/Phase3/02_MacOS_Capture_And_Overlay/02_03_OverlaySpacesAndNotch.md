# OverlaySpacesAndNotch — Chiến lược Overlay, Spaces, Menu Bar & Notch trên macOS

> Tài liệu này thiết kế `MacOverlayWindowPositioner` và cách điều phối cửa sổ chụp (`CaptureOverlayWindow`) trên macOS để vượt qua giới hạn *Displays have separate Spaces*, phủ kín menu bar/Dock, hoạt động trên ứng dụng fullscreen và tránh vùng khuyết camera (notch).

---

## 1. Vì sao macOS Nên Ưu tiên Mô hình Per-Monitor Fullscreen Coordinator?

Theo thiết kế chung trong `01_04_OverlayHostStrategy.md`, F-Shot đã có hai mô hình hiển thị overlay:
- **Mô hình 1:** 1 cửa sổ duy nhất phủ toàn bộ Virtual Desktop (Windows, Linux X11).
- **Mô hình 2:** N cửa sổ Fullscreen, mỗi cửa sổ gắn với 1 màn hình (Linux Wayland).

Trên macOS, mặc định hệ thống bật tùy chọn **"Displays have separate Spaces"**. Khi tùy chọn này bật:
- Một cửa sổ đơn lẻ trải dài qua 2 màn hình sẽ **bị WindowServer cắt cụt ở mép màn hình chứa nó**, không thể hiện sang màn hình thứ hai.
- Khi 2 màn hình có DPI khác nhau (MacBook Retina `2.0` + màn ngoài `1.0`), một cửa sổ trải dài qua ranh giới thường bị mờ nhòe do AppKit chọn backing scale của chỉ 1 màn hình.

**Quyết định thiết kế:**
- Mặc định chọn **Mô hình 2 (Per-Monitor Fullscreen Coordinator)** trên macOS — tái sử dụng chính kiến trúc điều phối đa cửa sổ đã xây dựng cho Wayland!
- Mỗi màn hình `i` nhận đúng `CaptureResult` đã chụp ở `backingScaleFactor` gốc của riêng màn hình đó → ảnh luôn nét 1:1 trên mọi màn hình.
- Khi người dùng xác nhận thao tác (Copy / Save / Pin / Esc), coordinator đóng đồng loạt tất cả N cửa sổ.

---

## 2. Cấu hình Thuộc tính `NSWindow` Bắt buộc (`MacOverlayWindowPositioner`)

Thông qua `Window.TryGetPlatformHandle()` (trên macOS Avalonia trả descriptor kiểu `NSWindow` handle) — **không dùng reflection** — `MacOverlayWindowPositioner` gọi native shim để áp dụng 4 cấu hình cốt lõi:

| Thuộc tính AppKit | Giá trị thiết lập | Mục đích |
| :--- | :--- | :--- |
| **`level`** | `NSScreenSaverWindowLevel` (hoặc `CGShieldingWindowLevel` = `1000`) | Nổi **cao hơn** menu bar, Dock, Control Center và mọi cửa sổ `TopMost` thông thường của ứng dụng khác. |
| **`collectionBehavior`** | `CanJoinAllSpaces` \| `FullScreenAuxiliary` \| `Stationary` \| `IgnoresCycle` | Cho phép overlay xuất hiện ngay trên **Space hiện tại**, kể cả khi user đang xem app ở chế độ **Fullscreen Space** (VD: YouTube fullscreen, VS Code fullscreen); không làm nhảy Space và không xuất hiện trong `Cmd+Tab` / Exposé. |
| **`styleMask`** | Borderless (không title bar, không shadow) | Loại bỏ bóng đổ và thanh tiêu đề để cửa sổ phủ kín chính xác từng pixel. |
| **`frame`** | Khớp toàn bộ `screen.frame` (quy đổi từ Top-Left sang Bottom-Left bằng `PrimaryHeight`) | Che kín **toàn bộ** màn hình bao gồm cả vùng sau menu bar và Dock (không dùng `visibleFrame`!). |

### Quản lý Focus & Phím `Esc`
- Khi mở overlay trên nhiều màn hình, kích hoạt (`makeKeyAndOrderFront` / `NSApp.activateIgnoringOtherApps`) cho cửa sổ trên **màn hình đang chứa con trỏ chuột** để người dùng có thể nhấn `Esc` / `Cmd+C` / `Enter` ngay lập tức mà không phải click thêm 1 lần.
- Đảm bảo cửa sổ overlay **không** ẩn thanh con trỏ crosshair riêng của F-Shot khi di chuyển qua vùng menu bar.

---

## 3. Xử lý Vùng Khuyết Camera (Notch) trên MacBook Đời Mới

Trên MacBook Pro 14"/16" và MacBook Air M2/M3/M4, thanh menu bar chứa **notch** ở chính giữa cạnh trên (`safeAreaInsets.top` thường ~32–38 points):
- **Nền ảnh chụp (`freeze-frame`):** vẫn hiển thị tràn toàn màn hình (bao gồm khu vực ngang hàng với notch), để vùng chọn không bị lệch tọa độ.
- **UI nổi (Toolbar / Thanh gợi ý / Hint Text):** nếu đặt toolbar hoặc thông báo trạng thái sát cạnh trên cùng màn hình (`y < safeAreaInsets.top`), các nút ở chính giữa sẽ bị notch che mất.
  - **Giải pháp:** `MacScreenEnumerator` cung cấp thông tin độ cao `safeAreaInsets.top` nội bộ trong `FShot.Platform.MacOS` (hoặc clamp tọa độ toolbar khi người dùng kéo vùng chọn sát mép trên màn hình có notch) để đảm bảo thanh công cụ luôn nằm gọn trong vùng nhìn thấy được.

---

## 4. Tương tác với Chế độ *Auto-Hide Menu Bar & Dock*

- Vì overlay đặt `level` trên cả menu bar/Dock và che kín toàn bộ `screen.frame`, ngay cả khi user bật tự động ẩn/hiện menu bar hoặc Dock, rê chuột tới mép màn hình trong khi đang kéo vùng chọn sẽ **không làm menu bar/Dock bật lên che mất vùng chọn**.
- Khi đóng overlay, hệ thống tự động khôi phục trạng thái focus trước đó cho ứng dụng đang làm việc của người dùng.
