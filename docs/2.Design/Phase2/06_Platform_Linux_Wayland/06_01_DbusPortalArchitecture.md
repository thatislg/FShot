# DbusPortalArchitecture — Kiến trúc Giao tiếp D-Bus & XDG Desktop Portal

> Tài liệu này thiết kế lớp nền giao tiếp D-Bus Session Bus bằng `Tmds.DBus.Protocol` cho `FShot.Platform.Linux`, đặc biệt giải quyết mô hình Request/Signal bất đồng bộ của `xdg-desktop-portal`.

---

## 1. Quản lý Kết nối Session D-Bus (`DbusConnectionManager`)

Mọi tính năng Wayland Portal (`Screenshot`, `GlobalShortcuts`, `Background`) cũng như `Notifications` và `FileManager1` đều giao tiếp qua **D-Bus Session Bus**:

1. **Khởi tạo Lazy Singleton:**
   - Lấy địa chỉ bus từ `DBusAddress.Session` (đọc biến môi trường `DBUS_SESSION_BUS_ADDRESS`).
   - Duy trì một kết nối `Connection` duy nhất dùng chung trong suốt vòng đời ứng dụng để tiết kiệm socket descriptor và nhận các tín hiệu bất đồng bộ (`ActionInvoked` của thông báo, `Activated` của phím tắt toàn cục).
2. **Tự động Kết nối lại & Xử lý Môi trường Thiếu D-Bus:**
   - Nếu `DBUS_SESSION_BUS_ADDRESS` trống hoặc kết nối thất bại (ví dụ chạy trong container headless / CI test), `DbusConnectionManager` trả về `Result.Error DbusUnavailable` một cách an toàn mà không làm crash ứng dụng.

---

## 2. Giao thức Request/Response Bất đồng bộ của `xdg-desktop-portal`

Khác với lời gọi RPC thông thường (gọi hàm và nhận ngay kết quả trả về), các API của **`org.freedesktop.portal.Desktop`** (tại `/org/freedesktop/portal/desktop`) hoạt động theo mô hình **2 pha** vì hệ thống có thể phải bật hộp thoại hỏi quyền người dùng:

1. Ứng dụng gọi method (ví dụ `Screenshot`), truyền vào một chuỗi ngẫu nhiên `handle_token` trong từ điển `options`.
2. Method trả về ngay lập tức một `ObjectPath` của đối tượng `org.freedesktop.portal.Request`.
3. Khi thao tác hoàn tất (chụp xong hoặc user nhấn Cancel), Portal phát tín hiệu **`org.freedesktop.portal.Request::Response(uint32 response, a{sv} results)`** trên chính `ObjectPath` đó!

### Bẫy Cạnh tranh (Race Condition) Kinh điển & Cách Phòng tránh

Nếu ứng dụng gọi method `Screenshot` **trước**, chờ nhận `ObjectPath` trả về rồi **mới** đăng ký lắng nghe signal `Response` trên `ObjectPath` đó:
- Trên các máy nhanh hoặc khi quyền đã được cấp sẵn (`interactive = false`), Portal chụp xong và **phát signal `Response` trước cả khi hàm `AddMatch` đăng ký lắng nghe signal kịp gửi tới D-Bus daemon!** Kết quả là ứng dụng chờ signal mãi mãi (treo timeout)!

### Thiết kế Quy trình Chuẩn Chống Race Condition (`PortalRequestExecutor`)

```mermaid
sequenceDiagram
    participant App as FShot (PortalRequestExecutor)
    participant Bus as Session D-Bus
    participant Portal as xdg-desktop-portal

    Note over App: 1. Sinh token duy nhất: "fshot_req_8a9f..."
    Note over App: 2. Tính trước expectedPath:<br/>/org/freedesktop/portal/desktop/request/{sender}/{token}
    App->>Bus: 3. Đăng ký lắng nghe Signal Response TRƯỚC trên expectedPath
    App->>Portal: 4. Gọi method (ví dụ Screenshot) với options["handle_token"] = token
    Portal-->>App: Trả về actualPath (nếu khác expectedPath hiếm gặp thì cập nhật match)
    Portal-->>Bus: 5. Phát Signal Response(code, results)
    Bus-->>App: Nhận Signal tức thì (không bao giờ lỡ!)
    App->>Bus: 6. Hủy đăng ký Signal watcher & trả kết quả về Async/Task
```

- **Quy tắc chuẩn hóa tên `sender` của Portal:** Lấy `Connection.UniqueName` (ví dụ `":1.142"`), bỏ dấu `:` ở đầu và thay mọi dấu `.` bằng dấu `_` → `"1_142"`. Khi đó đường dẫn đối tượng Request luôn được xác định trước 100%: `/org/freedesktop/portal/desktop/request/1_142/fshot_req_<guid>`.
- **Timeout Bảo vệ:** Mọi yêu cầu Portal đều gắn `CancellationToken` với timeout hợp lý (ví dụ `60 giây` nếu có thể hiện dialog cấp quyền, `10 giây` cho các tác vụ nền) để không bao giờ khóa vĩnh viễn trạng thái chụp.
- **Ánh xạ Mã `response` Chuẩn của Portal:**
  - `0u`: Thành công (`Ok results`).
  - `1u`: Người dùng nhấn hủy / từ chối hộp thoại (`Error CaptureError.UserCancelled`).
  - `2u`: Giao tác thất bại do lỗi nội bộ compositor (`Error CaptureError.CaptureApiNotAvailable`).
