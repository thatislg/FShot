# NotificationsClipboardAndExplorer — Thông báo, Trình quản lý File & Clipboard trên Linux

> Tài liệu này thiết kế 3 dịch vụ tương tác môi trường desktop dùng chung cho cả X11 và Wayland: `LinuxNotificationService`, `LinuxFileExplorerService` và `LinuxClipboardService`.

---

## 1. Dịch vụ Thông báo (`LinuxNotificationService`)

### 1.1 Giao tiếp D-Bus `org.freedesktop.Notifications`
Sử dụng kết nối Session D-Bus (`Tmds.DBus.Protocol`) gọi tới:
- **Destination:** `org.freedesktop.Notifications`
- **Object Path:** `/org/freedesktop/Notifications`
- **Interface & Method:** `org.freedesktop.Notifications.Notify`
  - `app_name`: `"F-Shot"`
  - `replaces_id`: `0u`
  - `app_icon`: `"org.fshot.FShot"` (hoặc `"camera-photo"` nếu chạy bản portable chưa cài icon hệ thống)
  - `summary`: `payload.Title`
  - `body`: `payload.Body`
  - `actions`: Nếu `payload.SavedFilePath.IsSome`, đính kèm cặp action `["default", <nhãn Mở thư mục>]`. Lắng nghe tín hiệu `ActionInvoked(id, action_key)` để gọi `LinuxFileExplorerService.RevealFile(path)` khi người dùng nhấp chuột vào thông báo!
  - `hints`: Đặt `urgency` (`1` cho thông thường, `2` nếu `payload.IsError = true`).
  - `expire_timeout`: `4000` (4 giây).

### 1.2 Fallback Tự động sang `NotificationWindow`
Trên các tiling WM tối giản (i3, dwm, Sway/Hyprland chưa khởi chạy `dunst` hay `mako`), lời gọi D-Bus `Notify` sẽ trả lỗi `org.freedesktop.DBus.Error.ServiceUnknown`. Khi đó service tự động chuyển sang hiển thị `NotificationWindow` sẵn có của `FShot.UI` (Avalonia).

---

## 2. Dịch vụ Trình quản lý File (`LinuxFileExplorerService`)

Thay thế hoàn toàn 3 lời gọi `explorer.exe` trong Phase 1:

1. **Highlight File Vừa Lưu (`RevealFile(filePath)`):**
   - **Ưu tiên 1 (Chuẩn FreeDesktop):** Gọi D-Bus **`org.freedesktop.FileManager1`** tại `/org/freedesktop/FileManager1`, method **`ShowItems(uris = ["file://" + fullPath], startupId = "")`**. Giao diện này được hỗ trợ đồng bộ bởi GNOME Files (Nautilus), KDE Dolphin, XFCE Thunar, Cinnamon Nemo — mở đúng thư mục và bôi sáng file ảnh vừa chụp giống hệt `explorer.exe /select` trên Windows!
   - **Ưu tiên 2 (Fallback):** Nếu hệ thống không có `FileManager1` (ví dụ trình quản lý file tối giản), lấy thư mục cha `Path.GetDirectoryName(filePath)` và gọi `OpenFolder`.
2. **Mở Thư mục (`OpenFolder(folderPath)`) & Mở URL (`OpenUrl(url)`):**
   - Trong Flatpak hoặc môi trường có Portal: có thể dùng `org.freedesktop.portal.OpenURI` (`OpenDirectory` / `OpenURI`).
   - Mặc định thông dụng: khởi chạy tiến trình `xdg-open` với `ArgumentList.Add(target)` (`UseShellExecute = false`, tuyệt đối không nối chuỗi shell để chống command injection khi tên thư mục có ký tự đặc biệt).

---

## 3. Dịch vụ Clipboard (`LinuxClipboardService`)

### 3.1 Đặc thù Quyền sở hữu Selection trên X11 & Wayland
Khác với Windows (`OleFlushClipboard` sao chép toàn bộ bitmap vào bộ nhớ hệ thống), trên cả X11 và Wayland:
- Ứng dụng gọi "Copy" thực chất chỉ tuyên bố mình là **Selection Owner** cho định dạng `image/png`.
- Dữ liệu byte PNG chỉ thực sự được truyền qua pipe khi ứng dụng đích (trình duyệt, Discord, Slack, GIMP) thực hiện lệnh **Paste**!
- Hệ quả: Nếu tiến trình F-Shot chạy ở chế độ one-shot CLI (ví dụ `fshot full -c`) rồi **thoát ngay lập tức**, dữ liệu vừa copy vào Avalonia `IClipboard` sẽ **biến mất ngay khi tiến trình kết thúc**.

### 3.2 Chiến lược Clipboard Hai Chế độ (Dual-Mode Clipboard Strategy)

```mermaid
flowchart TD
    CopyReq["SetImagePngAsync(pngBytes)"]
    HasDaemon{"Tiến trình hiện tại\nlà Daemon sống nền?"}
    AvaClip["Ghi qua Avalonia IClipboard\n(DataObject với MIME 'image/png')\nDaemon giữ sống Selection Owner"]
    IsWayland{"DisplayServer\nlà Wayland?"}
    WlCopy["Gọi 'wl-copy --type image/png'\n(wl-copy tự fork nền giữ clipboard)"]
    XClip["Gọi 'xclip -selection clipboard -t image/png -i'\n(xclip tự fork nền giữ clipboard)"]
    FallbackFork["Fallback nếu thiếu wl-copy/xclip:\nGiữ tiến trình nền tối đa 60s hoặc\nủy quyền lệnh copy sang Daemon qua IPC"]

    CopyReq --> HasDaemon
    HasDaemon -- "Có (GUI từ Daemon / PinWindow)" --> AvaClip
    HasDaemon -- "Không (One-shot CLI 'fshot full -c')" --> IsWayland
    IsWayland -- "Có" --> WlCopy
    IsWayland -- "Không (X11)" --> XClip
    WlCopy -. "Không tìm thấy binary" .-> FallbackFork
    XClip -. "Không tìm thấy binary" .-> FallbackFork
```

- Khi chạy trong **Daemon** (luồng sử dụng chính): dùng Avalonia `IClipboard` đặt `DataObject` chứa MIME `image/png` (kèm `image/bmp` tùy chọn). Vì daemon không thoát sau khi đóng `CaptureOverlayWindow`, ảnh trong clipboard tồn tại bền vững mà không cần bất kỳ công cụ ngoài nào.
- Khi chạy **One-shot CLI không qua Daemon**: ưu tiên pipe byte PNG vào `stdin` của `wl-copy` (Wayland) hoặc `xclip` (X11) — hai công cụ chuẩn trên Linux tự động fork một worker siêu nhẹ giữ selection sau khi CLI thoát.
