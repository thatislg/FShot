# ScreenCaptureAndColorSpace — Chụp Màn hình `ScreenCaptureKit` & Chuẩn hóa Màu `Display P3`

> Tài liệu này thiết kế `MacCaptureService` trong `FShot.Platform.MacOS`, ưu tiên `ScreenCaptureKit` chính thức của Apple, hỗ trợ freeze-frame đồng bộ, fallback cho macOS cũ và xử lý chính xác không gian màu (Color Space).

---

## 1. Kiến trúc Hai Tầng Chụp Màn hình

```mermaid
flowchart TD
    Req["Yêu cầu chụp\n(Screen / Cursor / Virtual)"] --> Preflight{"CGPreflightScreenCaptureAccess()"}
    Preflight -- "false" --> Denied["Trả Error CaptureError.PermissionDenied\n(không mở ảnh trống)"]
    Preflight -- "true" --> Ver{"Phiên bản macOS"}
    Ver -- ">= 14.0 (Sonoma+)" --> SCSM["SCScreenshotManager.captureImage\n(Nhanh, single-shot chuẩn Apple)"]
    Ver -- "12.3 – 13.x (Monterey/Ventura)" --> SCStream["SCStream Single-Frame Capture\n(Tạo stream, lấy 1 CMSampleBuffer, stop ngay)"]
    Ver -- "< 12.3 hoặc lỗi khởi tạo SCK" --> CG["Fallback: CGDisplayCreateImage\n(CoreGraphics legacy)"]
    SCSM --> Color["Chuẩn hóa Pixel & Color Space\n(BGRA8888, sRGB)"]
    SCStream --> Color
    CG --> Color
    Color --> Out["Ok CaptureResult"]
```

### Quy ước lọc cửa sổ khi chụp (`SCContentFilter`)
- Loại bỏ chính cửa sổ overlay của F-Shot (nếu đang mở trước khi re-capture) bằng cách lọc `excludingApplications` theo `NSRunningApplication.currentApplication`.
- Đảm bảo **giữ lại** menu bar, Dock, desktop wallpaper và các cửa sổ đang ở chế độ Fullscreen trên Space hiện tại của display đó.
- Đặt `showsCursor = false` mặc định (để con trỏ chuột không bị dính vào ảnh chụp trừ khi cấu hình tương lai yêu cầu).

---

## 2. Xử lý Độ phân giải & Retina (`SCStreamConfiguration`)

- Khi cấu hình `SCStreamConfiguration` cho một `SCDisplay`:
  - `width = display.width * backingScaleFactor` (physical pixel width).
  - `height = display.height * backingScaleFactor` (physical pixel height).
  - `pixelFormat = kCVPixelFormatType_32BGRA` (khớp trực tiếp với định dạng `Bgra32` của `CaptureResult` và `SKColorType.Bgra8888` của SkiaSharp — **không cần đảo kênh R/B**).
  - `queueDepth = 1` (với nhánh `SCStream` macOS 12.3–13.x).
- **Bảo đảm Freeze-Frame trên đa màn hình:**
  - `CaptureVirtualScreenAsync()` gọi chụp song song tất cả các display đang active trong cùng một thời điểm trước khi mở bất kỳ cửa sổ overlay nào, sau đó mới ghép (nếu dùng single-surface) hoặc lưu giữ theo từng màn hình (khi dùng Per-Monitor Fullscreen Coordinator).
  - Nhờ chụp trước khi mở overlay, chuyển động trên video/animation hoặc menu dropdown (right-click context menu) được đóng băng đúng tích tắc nhấn phím tắt.

---

## 3. Chuẩn hóa Không gian Màu (Color Space: `Display P3` → `sRGB`)

Đây là vấn đề chất lượng ảnh rất dễ bị bỏ qua trên MacBook:
- Màn hình tích hợp của MacBook Pro / MacBook Air và Studio Display dùng dải màu rộng **`Display P3`**.
- Nếu lấy raw pixel trực tiếp từ `CGImage` mang profile `Display P3` rồi diễn giải thô như `sRGB` trong `CaptureResult` / SkiaSharp / PNG xuất ra:
  - Các màu đỏ, cam, xanh lá trong ảnh chụp sẽ bị **bạc màu hoặc sai sắc độ** khi dán sang trình duyệt, Slack hoặc xem trên Windows/Linux.
- **Chiến lược thiết kế:**
  - Khi vẽ/chuyển đổi `CGImage` sang buffer `byte[]` (`CGBitmapContext` 32-bit BGRA, `premultipliedFirst | byteOrder32Little`), chỉ định đích **`CGColorSpaceCreateWithName(kCGColorSpaceSRGB)`**.
  - CoreGraphics tự động chuyển đổi (color-match) từ `Display P3` sang `sRGB` bằng SIMD phần cứng trong < 2 ms.
  - Đảm bảo 100% ảnh xuất ra đồng nhất màu sắc trên cả macOS, Windows và Linux mà không phải sửa `FShot.Core` hay `FShot.Rendering.Skia`.

---

## 4. Ánh xạ Lỗi Chuẩn Hóa (`CaptureError`)

| Tình huống phía macOS | Ánh xạ về `CaptureError` hiện có |
| :--- | :--- |
| `CGPreflightScreenCaptureAccess() == false` hoặc mã lỗi `SCStreamErrorUserDeclined` | `CaptureError.PermissionDenied` (hoặc `UserCancelled` nếu người dùng chủ động bấm Deny trên prompt macOS 15+) |
| `screenIndex` vượt quá số display active hoặc màn hình vừa bị ngắt kết nối | `CaptureError.ScreenNotFound screenIndex` |
| Không tìm thấy `SCShareableContent` hoặc ảnh trả về `0×0` | `CaptureError.SurfaceIsEmpty` |
| Chạy trong môi trường SSH không có WindowServer (`Headless`) | `CaptureError.CaptureApiNotAvailable` |
| Các lỗi CoreGraphics / ScreenCaptureKit khác | `CaptureError.Unknown detail` |
