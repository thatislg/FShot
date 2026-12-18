# UnixSocketSingleInstance — Thiết kế Single-Instance & IPC bằng Unix Domain Socket

> Tài liệu này thiết kế `LinuxSingleInstanceService` thay thế cho cơ chế Win32 Named Mutex + Named Pipe, đảm bảo hiệu năng phản hồi tức thì khi người dùng bấm phím tắt gọi `fshot gui`.

---

## 1. Lý do Chọn Unix Domain Socket làm Cả Khóa Lẫn Kênh IPC

Trên Linux, `System.Threading.Mutex` có tên (`Global\...`) của .NET hoặc file lock `flock` tách rời khỏi kênh truyền dữ liệu thường gặp vấn đề bỏ lại tài nguyên mồ côi khi tiến trình bị `SIGKILL` (`kill -9`).
Sử dụng trực tiếp **Unix Domain Socket (`AddressFamily.Unix`, `SocketType.Stream`)** tại `<RuntimeDir>/fshot.sock` giải quyết gọn cả hai bài toán (khóa định danh + truyền `IpcMessage` JSON) với cơ chế tự phục hồi sau crash.

---

## 2. Quy trình Khởi tạo & Chống Stale Socket (Crash Recovery)

```mermaid
flowchart TD
    Start["fshot khởi động (không có --allow-multiple)"]
    Exists{"File fshot.sock\nđã tồn tại?"}
    Bind1["Tạo Socket & Bind(fshot.sock)\nChế độ quyền 0600, Listen()"]
    TryConn["Thử Connect(fshot.sock)\ntimeout = 500ms"]
    Send["Gửi IpcMessage JSON + '\\n'\nĐợi ACK ngắn / Flush & Đóng"]
    ExitSec["Trả về SecondaryInstanceForwarded\n(Process thoát mã 0)"]
    Unlink["Socket mồ côi (ECONNREFUSED)!\nXóa file fshot.sock cũ"]
    Server["Khởi chạy vòng lặp Accept bất đồng bộ\nTrả về FirstInstance(lease)"]

    Start --> Exists
    Exists -- "Không" --> Bind1
    Bind1 -- "Thành công" --> Server
    Bind1 -- "EADDRINUSE (Race)" --> TryConn
    Exists -- "Có" --> TryConn
    TryConn -- "Kết nối thành công\n(Daemon đang sống)" --> Send --> ExitSec
    TryConn -- "ECONNREFUSED / ENOENT\n(Daemon cũ đã crash)" --> Unlink --> Bind1
```

### Chi tiết xử lý Cạnh tranh (Race Condition) & Bảo mật
1. **Đảm bảo quyền truy cập `0600`:** Thư mục cha `<RuntimeDir>` (`$XDG_RUNTIME_DIR/fshot` hoặc `/tmp/fshot-<uid>`) được tạo với quyền `0700` trước khi `Bind`. Ngay sau khi `Bind`, đặt quyền file socket chỉ cho phép chủ sở hữu đọc/ghi, ngăn user khác gửi lệnh chụp trái phép vào phiên làm việc hiện tại.
2. **Xử lý Stale Socket an toàn:** Khác với Windows (kernel tự thu hồi Named Pipe khi tiến trình tắt), trên Linux file `fshot.sock` trên đĩa vẫn còn lại nếu daemon trước đó bị `SIGKILL` hoặc sập nguồn. Bằng cách thử `Connect` trước:
   - Nếu `Connect` thành công: chắc chắn 100% có một daemon F-Shot đang lắng nghe → chuyển tiếp tham số CLI.
   - Nếu `Connect` ném `SocketException` với `SocketError.ConnectionRefused`: chắc chắn không có tiến trình nào giữ socket đó → an toàn `File.Delete(socketPath)` và `Bind` làm daemon mới.
3. **Dọn dẹp khi Thoát Bình thường:** Đối tượng `lease: IDisposable` trả về trong `FirstInstance(lease)` đóng `Socket` listener, hủy `CancellationToken` của vòng lặp nhận lệnh và xóa file `fshot.sock` khi `App` shutdown (cộng thêm đăng ký xử lý tín hiệu `SIGTERM` / `SIGINT` thông qua `PosixSignalRegistration` của .NET 8).

---

## 3. Giao thức Truyền Thông điệp (`IpcMessage`)

- **Định dạng gói tin:** Chuỗi JSON UTF-8 của `IpcMessage` (`Arguments`, `Timestamp`, `WorkingDirectory`), kết thúc bằng ký tự xuống dòng `\n` (hoặc đóng chiều gửi `SocketShutdown.Send` sau khi flush), giới hạn kích thước tối đa `64 KB` mỗi kết nối để chống treo bộ nhớ nếu có dữ liệu rác.
- **Độ trễ mục tiêu:** Thời gian từ lúc người dùng bấm phím tắt gọi `fshot gui` (secondary instance) tới lúc daemon nhận được `IpcMessage` qua Unix Domain Socket phải **dưới 15–25 ms**, giúp trải nghiệm bấm phím chụp màn hình trên Wayland qua Custom Shortcut nhanh tương đương native hotkey.
