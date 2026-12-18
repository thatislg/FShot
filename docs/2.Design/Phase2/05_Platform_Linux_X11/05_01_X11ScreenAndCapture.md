# X11ScreenAndCapture — Thiết kế Liệt kê Màn hình & Chụp Tốc độ cao trên X11

> Tài liệu này thiết kế chi tiết `X11ScreenEnumerator` và `X11CaptureService` trong `FShot.Platform.Linux`, sử dụng P/Invoke trực tiếp tới `libX11.so.6`, `libXrandr.so.2` và `libXext.so.6`.

---

## 1. Liệt kê Màn hình & DPI trên X11 (`X11ScreenEnumerator`)

### 1.1 Nguồn Dữ liệu Màn hình
Trên phiên X11 đa màn hình, X11 ghép tất cả màn hình vật lý vào một `RootWindow` duy nhất (tương đương Virtual Screen của Windows). Để biết ranh giới từng màn hình:
1. **Khi Avalonia Application đã khởi tạo:** Tận dụng `Screens.All` của Avalonia kết hợp kiểm chứng qua `XRandR`.
2. **Truy vấn Trực tiếp qua `libXrandr.so.2` (Hoạt động cả ở chế độ CLI `fshot screen -n 0` trước khi mở cửa sổ):**
   - Gọi `XRRGetMonitors(display, rootWindow, getActive = true, &monitorCount)` (chuẩn RandR 1.5+, gộp đúng cả các màn hình ghép MST).
   - Nếu X server cũ hơn RandR 1.5, fallback sang `XRRGetScreenResourcesCurrent` + duyệt các `CRTC` đang có `mode != 0`.
   - Với mỗi monitor, trích xuất:
     - `Name`: `XGetAtomName(display, monitorInfo.Name)` (ví dụ `"DP-1"`, `"HDMI-A-1"`).
     - `IsPrimary`: `monitorInfo.Primary <> 0`.
     - Tọa độ physical pixel `(x, y, width, height)`.

### 1.2 Xử lý Hệ số Tỉ lệ DPI (`ScaleFactor`) trên X11
- Đọc hệ số scale theo thứ tự ưu tiên chuẩn trên Linux X11:
  1. Scaling của màn hình tương ứng từ Avalonia `Screen.Scaling` (nếu UI lifetime đã sẵn sàng).
  2. Biến môi trường `AVALONIA_SCREEN_SCALE_FACTORS` / `GDK_SCALE` / `QT_SCALE_FACTOR`.
  3. Thuộc tính `Xft.dpi` từ `XResourceManagerString(display)` (`scale = Xft.dpi / 96.0`, ví dụ `144` → `1.5`, `192` → `2.0`).
  4. Mặc định `1.0`.
- Từ tọa độ physical `(px, py, pw, ph)` và `scale`, quy đổi sang `VirtualBounds` logical (DIP) khớp công thức của `FShot.Core.Geometry` để `CaptureResult.LogicalSelectionToPhysical` cắt chuẩn từng pixel.

---

## 2. Chụp Màn hình X11 (`X11CaptureService`)

### 2.1 Kiến trúc Hai Tầng: MIT-SHM (`XShmGetImage`) + Fallback (`XGetImage`)

```
┌───────────────────────────────────────────────────────────────────┐
│                         X11CaptureService                         │
│                                                                   │
│   1. Mở kết nối XOpenDisplay(null) riêng cho phiên chụp           │
│   2. Xác định vùng cần chụp (Toàn RootWindow hoặc 1 Monitor)      │
│   3. Kiểm tra XShmQueryExtension(display)                         │
│        ├── Có hỗ trợ Local Shared Memory ──► XShmCapturePath      │
│        │   (Zero-copy qua socket X11, ~3–8ms cho màn 4K!)         │
│        └── Không hỗ trợ (SSH X11 / Container) ──► XGetImagePath   │
│            (Truyền qua X11 socket chuẩn, tương thích 100%)        │
└───────────────────────────────────────────────────────────────────┘
```

### 2.2 Quy trình Thực thi & Chuyển đổi Pixel Format
1. **Xác định Vùng Chụp:**
   - `CaptureVirtualScreenAsync`: chụp toàn bộ `(0, 0, rootWidth, rootHeight)` của `XDefaultRootWindow(display)`.
   - `CaptureScreenAsync(index)`: lấy `ScreenInfo` thứ `index`, chỉ chụp đúng hình chữ nhật physical `(x, y, w, h)` của monitor đó trên `RootWindow` (nếu vượt biên `RootWindow` thì clamp vào biên hợp lệ).
   - `CaptureCursorScreenAsync`: gọi `XQueryPointer` lấy tọa độ `(root_x, root_y)` của con trỏ chuột, tìm màn hình chứa điểm này rồi chụp màn hình đó.
2. **Định dạng Pixel (`ZPixmap` → `PixelFormat.Bgra32`):**
   - Yêu cầu `format = ZPixmap` và `plane_mask = AllPlanes`.
   - Trên hầu hết X server hiện đại (TrueColor depth 24 hoặc 32, little-endian x64/arm64), mỗi pixel chiếm 32 bit (`bits_per_pixel = 32`) theo thứ tự byte bộ nhớ `B, G, R, X/A`.
   - Vì byte thứ 4 (`X` / Alpha) trên X11 depth 24 thường có giá trị `0x00` (hoặc không xác định), bộ chuyển đổi `XImageToBitmapAdapter` thực hiện bước chuẩn hóa nhanh (ép kênh Alpha `byte[i + 3] = 0xFF` trên bản sao managed `byte[]`) để SkiaSharp không hiểu nhầm toàn bộ ảnh chụp bị trong suốt!
   - Nếu gặp cấu hình hiếm (`bits_per_pixel = 24` đóng gói 3 byte hoặc RGB masks đảo chiều theo `red_mask`/`green_mask`/`blue_mask`), bộ chuyển đổi đọc trực tiếp bitmask từ cấu trúc `XImage` để giải mã chính xác về `PixelFormat.Bgra32`.

---

## 3. Quản lý Vòng đời Tài nguyên Unmanaged trên X11

- **Cô lập `Display*` theo Phiên hoặc Mutex:** Thư viện `libX11` không an toàn đa luồng trên cùng một con trỏ `Display*` nếu không cấu hình `XInitThreads` đồng bộ với Avalonia. Do đó `X11CaptureService` mở một `Display*` độc lập bằng `XOpenDisplay(null)` và luôn đóng bằng `XCloseDisplay(display)` trong khối `finally` (hoặc tái sử dụng dưới sự bảo vệ của khóa độc quyền).
- **Giải phóng `XImage` & Shared Memory:**
  - Đường `XGetImage`: luôn gọi `XDestroyImage(ximage)` ngay sau khi `Marshal.Copy` sang mảng managed `byte[]`.
  - Đường `XShmGetImage`: trình tự dọn dẹp bắt buộc trong `finally`: `XShmDetach(display, &shminfo)` → `XSync(display, false)` → `XDestroyImage(ximage)` → `shmdt(shminfo.shmaddr)` → `shmctl(shminfo.shmid, IPC_RMID, IntPtr.Zero)` để không bao giờ để rò rỉ phân vùng System V Shared Memory trong kernel (`ipcs -m`).
- **Bẫy Lỗi X11 (`BadMatch`):** Nếu màn hình vừa thay đổi độ phân giải đúng tích tắc gọi `XGetImage`, Xlib mặc định có thể chấm dứt tiến trình nếu không bắt lỗi; cần kiểm tra chặt ranh giới `(x + w <= rootW, y + h <= rootH)` ngay sau `XGetWindowAttributes` trước khi chụp.
