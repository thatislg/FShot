# ScreenEnumerationAndCoordinates — Liệt kê Màn hình, Hệ tọa độ & Mixed-DPI trên macOS

> Tài liệu này thiết kế `MacScreenEnumerator` trong `FShot.Platform.MacOS`, xử lý khác biệt hệ tọa độ giữa AppKit (`NSScreen`) và CoreGraphics (`CGDisplay`), màn hình Retina mixed-DPI và vùng khuyết camera (notch).

---

## 1. Xung đột Hệ tọa độ trên macOS (CoreGraphics vs AppKit)

Đây là nguồn gốc phổ biến nhất của lỗi lệch vùng chọn và đặt sai vị trí cửa sổ trên macOS:

```mermaid
flowchart LR
    subgraph CG ["CoreGraphics / Avalonia / FShot.Core"]
        CGOrigin["Gốc (0, 0): Góc TRÊN-TRÁI\nMàn hình chính\nTrục Y hướng XUỐNG ↓"]
    end

    subgraph AK ["AppKit (NSScreen / NSWindow)"]
        AKOrigin["Gốc (0, 0): Góc DƯỚI-TRÁI\nMàn hình chính\nTrục Y hướng LÊN ↑"]
    end

    CG -- "Y_ak = PrimaryHeight - (Y_cg + Height)" --> AK
    AK -- "Y_cg = PrimaryHeight - (Y_ak + Height)" --> CG
```

### Quy tắc bất biến trong `FShot.Platform.MacOS`
- **Toàn bộ dữ liệu trả ra ngoài `IScreenEnumerator` (`ScreenInfo.VirtualBounds`) bắt buộc phải dùng hệ tọa độ Top-Left (CoreGraphics / Avalonia).**
- Mọi phép quy đổi sang hệ tọa độ Bottom-Left của AppKit (`NSWindow.setFrame`) chỉ được phép nằm gói gọn bên trong `MacOverlayWindowPositioner`.
- Nhớ lấy **`PrimaryHeight` từ màn hình chính** (màn hình có `CGDisplayBounds.origin == (0, 0)`), **không** lấy từ chiều cao của màn hình phụ đang xét!

---

## 2. Nguồn Dữ liệu của `MacScreenEnumerator`

Kết hợp ưu điểm của cả hai API macOS để hoạt động chính xác **kể cả ở chế độ CLI headless** (trước khi mở cửa sổ Avalonia):

1. **Tầng hình học (`CoreGraphics`):**
   - Gọi `CGGetActiveDisplayList` để lấy danh sách `CGDirectDisplayID` đang bật (loại bỏ các màn hình bị mirror trùng lặp bằng cách kiểm tra `CGDisplayIsMain` / `CGDisplayMirrorsDisplay`).
   - Đọc `CGDisplayBounds(displayId)` → thu được tọa độ **logical points** đã nằm sẵn trên hệ trục Top-Left (hỗ trợ cả tọa độ âm khi màn phụ ở bên trái hoặc phía trên màn hình chính).
2. **Tầng thông tin hiển thị (`NSScreen` qua native shim):**
   - Khớp từng `NSScreen` với `CGDirectDisplayID` thông qua khóa `NSScreenNumber` trong `screen.deviceDescription`.
   - Trích xuất:
     - `backingScaleFactor`: hệ số DPI thực tế (`2.0` cho Retina, `1.0` cho màn hình chuẩn).
     - `localizedName`: tên hiển thị thân thiện (ví dụ `"Built-in Retina Display"`, `"DELL U2723QE"`).
     - `safeAreaInsets.top`: độ cao vùng khuyết camera (**notch** trên MacBook Pro/Air đời mới; bằng `0` trên màn thường).
     - `visibleFrame`: vùng làm việc không tính menu bar & Dock (hữu ích khi định vị toolbar / cửa sổ `Settings`).
3. **Đọc vị trí con trỏ chuột (`TryGetScreenAtCursor`):**
   - Tạo sự kiện rỗng `CGEventCreate(null)` và đọc `CGEventGetLocation(evt)` → trả về tọa độ con trỏ chuột theo đúng hệ Top-Left của `CGDisplayBounds`.
   - Khớp điểm này vào `ScreenInfo.Contains(point)`.

---

## 3. Ánh xạ `ScaleFactor` & Kích thước Vật lý (Mixed-DPI)

- Trong `ScreenInfo`:
  - `VirtualBounds`: đơn vị là **macOS logical points** (tương đương DIP của Avalonia).
  - `ScaleFactor`: bằng `backingScaleFactor` (`1.0` hoặc `2.0`).
  - `PhysicalSize`: bằng `(width * backingScaleFactor, height * backingScaleFactor)` — khớp chính xác kích thước framebuffer thực tế khi chụp bằng `ScreenCaptureKit`.
- **Ví dụ kiểm chứng Mixed-DPI:**
  - Màn chính MacBook (`1512 × 982` points, `ScaleFactor = 2.0`) → ảnh chụp `3024 × 1964` px.
  - Màn phụ đặt bên phải (`1920 × 1080` points, `ScaleFactor = 1.0`, `VirtualBounds.X = 1512`) → ảnh chụp `1920 × 1080` px.
  - Khi người dùng kéo vùng chọn trên màn phụ tại `X_logical = 100`, `CaptureResult.LogicalSelectionToPhysical` nhân với `ScaleFactor = 1.0` của chính màn hình đó → cắt trúng pixel thực tế không bị nhòe hay lệch tỉ lệ!

---

## 4. Xử lý Hot-Plug / Thay đổi Màn hình

- Màn hình MacBook có thể gập nắp (clamshell mode), cắm/rút màn ngoài Thunderbolt hoặc bật Sidecar/AirPlay bất cứ lúc nào.
- Do đó `MacScreenEnumerator.GetScreens()` **không cache tĩnh** danh sách màn hình suốt vòng đời daemon; mỗi lần mở overlay hoặc gọi CLI `fshot screen`, danh sách được truy vấn trực tiếp từ WindowServer (chi phí < 1 ms).
- Đăng ký `CGDisplayRegisterReconfigurationCallback` (tùy chọn) để chỉ làm mới menu chọn màn hình trong `TrayIcon` khi cấu hình màn hình thay đổi.
