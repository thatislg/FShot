# X11HotkeysAndOverlay — Thiết kế Phím tắt Toàn cục & Định vị Overlay trên X11

> Tài liệu này thiết kế `X11GlobalHotkeyService` (`XGrabKey`) và `X11OverlayWindowPositioner` đảm bảo cửa sổ chụp phủ đè lên cả thanh taskbar/panel trên mọi Window Manager X11.

---

## 1. Thiết kế Phím tắt Toàn cục trên X11 (`X11GlobalHotkeyService`)

### 1.1 Bẫy Kinh điển của `XGrabKey`: Lock Modifiers (`NumLock` & `CapsLock`)
Trên X11, mặt nạ `modifiers` trong sự kiện bàn phím bao gồm cả trạng thái đèn **CapsLock (`LockMask`)** và **NumLock (`Mod2Mask`)**!
- Nếu chỉ gọi `XGrabKey(display, keycode, ControlMask, rootWindow, ...)` một lần duy nhất, thì khi người dùng đang bật **NumLock** (trạng thái mặc định của 99% bàn phím PC!), tổ hợp phím nhấn thực tế gửi lên X server là `ControlMask | Mod2Mask` → **phím tắt hoàn toàn không kích hoạt!**
- **Giải pháp bắt buộc:** Với mỗi phím tắt cần đăng ký có mặt nạ cơ sở `baseMod` (`ShiftMask`, `ControlMask`, `Mod1Mask` cho Alt, `Mod4Mask` cho Super), service tự động đăng ký tổ hợp cả **4 biến thể Lock**:
  1. `baseMod`
  2. `baseMod ||| LockMask` (CapsLock bật)
  3. `baseMod ||| Mod2Mask` (NumLock bật)
  4. `baseMod ||| LockMask ||| Mod2Mask` (Cả CapsLock và NumLock cùng bật)

### 1.2 Xử lý Xung đột `BadAccess` (Không làm Crash Ứng dụng)
- Nếu một ứng dụng khác (ví dụ trình chụp mặc định của GNOME/XFCE hoặc Flameshot đang chạy song song) đã grab trước phím `XK_Print`, X server sẽ phát lỗi bất đồng bộ `BadAccess` (mã lỗi `10`).
- Nếu không cài custom error handler cho Xlib, lỗi X11 chưa xử lý sẽ gọi `exit(1)` làm chết ngay tiến trình F-Shot!
- **Thiết kế An toàn:**
  - Trước khi thực hiện chuỗi `XGrabKey` rồi `XSync(display, false)`, bọc tạm thời `XSetErrorHandler` cục bộ để ghi nhận cờ `grabFailed = true` khi gặp `BadAccess` rồi khôi phục handler cũ.
  - Nếu `grabFailed`, bỏ qua phím bị chiếm, ghi log rõ nguyên nhân và trả về `HotkeyRegistrationStatus.PartiallyRegistered` để UI thông báo cho người dùng giải phóng phím `Print` trong cài đặt DE.

### 1.3 Kiến trúc Luồng Lắng nghe & Cơ chế Dừng Sạch (Non-blocking Shutdown)
1. Mở một kết nối `Display*` riêng biệt chuyên phục vụ hotkey thread (hoàn toàn tách khỏi luồng render X11 của Avalonia).
2. Không gọi thẳng `XNextEvent(display)` chặn vô thời hạn mà không có đường đánh thức! Thay vào đó:
   - Lấy file descriptor của kết nối X11 qua `XConnectionNumber(display)`.
   - Kết hợp với một cặp `pipe` tự đánh thức (self-pipe trick) hoặc `poll()` có kiểm tra `XPending(display) > 0`.
   - Khi cần `UpdateBindings` (rebind động khi sửa `config.json`) hoặc `Dispose()`, luồng chính ghi 1 byte vào wake-up pipe → luồng lắng nghe tỉnh dậy ngay lập tức, thực hiện `XUngrabKey` sạch sẽ và đóng `XCloseDisplay`.
3. Khi bắt được sự kiện `KeyPress` khớp `(keycode, baseMod)`, dispatch callback `onTriggered(action)` về `Dispatcher.UIThread.Post`.

---

## 2. Định vị Cửa sổ Overlay trên X11 (`X11OverlayWindowPositioner`)

Trên X11, các Window Manager (Mutter trên GNOME X11, KWin trên KDE X11, Xfwm4, i3) thường cố gắng "ép" cửa sổ ứng dụng thông thường nằm lọt trong `WorkingArea` (né thanh Top Bar / Dock) hoặc giới hạn kích thước cửa sổ không vượt quá 1 màn hình.

Để `CaptureOverlayWindow` phủ tuyệt đối `1:1` lên toàn bộ ảnh chụp Virtual Screen (đè lên cả Top Bar, Panel, Dock trên mọi màn hình):

1. **Cấu hình Thuộc tính Avalonia Window:**
   - `WindowDecorations = WindowDecorations.None`
   - `Topmost = true`
   - `CanResize = false`
   - `ShowInTaskbar = false` (tránh làm thanh taskbar nhảy layout đúng lúc mở overlay!)
2. **Thiết lập EWMH Atoms & X11 Geometry qua XID:**
   - Lấy X11 Window ID (`XID`) từ `Window.TryGetPlatformHandle()` (descriptor `"XID"`).
   - Đặt `_NET_WM_STATE` gồm `_NET_WM_STATE_ABOVE`, `_NET_WM_STATE_STAYS_ON_TOP` và `_NET_WM_STATE_SKIP_TASKBAR` + `_NET_WM_STATE_SKIP_PAGER`.
   - Đặt `_NET_WM_BYPASS_COMPOSITOR = 1` (gợi ý compositor tắt hiệu ứng fade/slide animation khi mở cửa sổ chụp, giúp overlay xuất hiện tức khắc 0ms không bị chớp khung hình!).
   - Gọi `XMoveResizeWindow` đặt chính xác `(physicalX, physicalY, physicalWidth, physicalHeight)` của `VirtualBounds` ngay khi cửa sổ map lên màn hình, rồi gọi `XRaiseWindow` và `XSetInputFocus` để nhận phím `Esc` / phím tắt công cụ vẽ ngay lập tức mà không cần click chuột lần đầu.
