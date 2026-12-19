# ISSUE — Copy ảnh vào Clipboard fail âm thầm trên KDE Wayland (thiếu `wl-copy` + bỏ qua kết quả)

> Trạng thái: **ĐÃ SỬA (RESOLVED)** — build xanh, 52 test Linux pass, verify runtime thành công (dán ra ảnh).
> Ngày phát hiện & xử lý: 2026-12-19.
> Liên quan: `LinuxClipboardService.fs`, `LinuxPlatformServicesFactory.fs`, `CaptureCanvas.axaml.fs`, `App.axaml.fs`.
> Log phân tích: `~/.local/state/FShot/logs/FShot_Current.log`.

---

## 1. Bối cảnh & Triệu chứng

- Trên KDE Wayland, người dùng bấm **Copy** (hoặc `Ctrl+C`) vùng chọn → app hiện notification "đã copy".
- Nhưng khi **dán** vào app khác, kết quả là **nội dung clipboard cũ** (ví dụ đường dẫn thư mục đã copy trước đó), không phải ảnh vừa chụp.

---

## 2. Phân tích nguyên nhân gốc

Từ log:
```
[11:44:44.627] [CaptureCanvas] Clipboard copy result: Error (ExternalToolMissing "wl-copy")
[11:44:44.627] [CaptureCanvas] Copy completed successfully, dispatching ExportCompleted true
```

Hai lỗi chồng nhau:

1. **`LinuxClipboardService` chỉ dùng công cụ ngoài `wl-copy`/`xclip`:**
   - Máy KDE Wayland **không cài** `wl-copy`, `xclip`, `xsel` (chỉ có `gdbus`).
   - → `Process.Start("wl-copy")` ném `Win32Exception` → trả `Error (ExternalToolMissing "wl-copy")` → clipboard không được ghi.
   - Thiết kế `04_04_NotificationsClipboardAndExplorer.md` (mục 3.2 "Dual-Mode Clipboard Strategy") đã quy định: **khi chạy trong Daemon/GUI phải dùng Avalonia `IClipboard`** (đặt `DataObject`/`DataTransfer` MIME `image/png`), vì daemon không thoát nên Selection Owner tồn tại bền vững — **không cần tool ngoài**. Code chưa hiện thực nhánh này.

2. **Bug bỏ qua kết quả copy (UI):**
   - `CaptureCanvas.ExecuteStartExportCore` (nhánh `CopyToClipboard`) và `App.deliverCaptureResult` **không kiểm tra** `copyResult` — dù `Error` vẫn gọi `TriggerExportCompleted(Copied)` + notification `CopySuccess`.

---

## 3. Giải pháp đã thực thi

### 3.1. `src/FShot.Platform.Linux/Clipboard/LinuxClipboardService.fs` — viết lại theo chiến lược 2 chế độ
- Thêm tham số `avaloniaClipboard: (unit -> IClipboard option) option` (callback đọc clipboard Avalonia khi copy thật sự diễn ra).
- `SetImagePngAsync` / `SetTextAsync`: **ưu tiên ghi qua Avalonia `IClipboard`** (nếu callback trả về `Some clipboard`):
  ```fsharp
  let dt = new DataTransfer()
  let fmt = DataFormat.CreateBytesPlatformFormat("image/png")
  dt.Add(DataTransferItem.Create(fmt, bytes))
  clip.SetDataAsync(dt).GetAwaiter().GetResult()
  ```
  - Văn bản: `DataTransferItem.CreateText(text)`.
- **Fallback tool ngoài** (`wl-copy`/`xclip`) chỉ khi **không có clipboard Avalonia** (one-shot CLI headless, không có `Application.Current`/cửa sổ).

### 3.2. `src/FShot.Platform.Linux/LinuxPlatformServicesFactory.fs` — wire callback
- Thêm `tryAvaloniaClipboard ()`: đọc `Application.Current` → `IClassicDesktopStyleApplicationLifetime` → `MainWindow.Clipboard` (hoặc `Windows |> Seq.tryHead`).
- Cả nhánh X11 và Wayland đều truyền `Some tryAvaloniaClipboard` vào `LinuxClipboardService`.

### 3.3. `src/FShot.UI/SkiaCanvas/CaptureCanvas.axaml.fs` — kiểm tra kết quả copy
- Nhánh `CopyToClipboard`: `match copyResult with Error err -> báo Failed | Ok () -> ...` (chỉ báo `Copied` + thực hiện `SaveAfterCopy` khi thật sự `Ok`).

### 3.4. `src/FShot.UI/App.axaml.fs` — `deliverCaptureResult`
- Chỉ hiện notification `CopySuccess` khi `copyResult = Ok ()`; ngược lại ghi log `copy FAILED`.

---

## 4. Kết quả

- **Build:** xanh (`0 Error`).
- **Test:** `FShot.Platform.Linux.Tests` → `52 passed, 0 failed`.
- **Verify runtime:** log chuyển từ `Error (ExternalToolMissing "wl-copy")` → `Ok ()`; người dùng dán thử ra ảnh thành công.
  ```
  [11:58:14.397] [CaptureCanvas] Clipboard copy result: Ok ()
  [11:58:14.397] [CaptureCanvas] Copy completed successfully, dispatching ExportCompleted true
  ```

---

## 5. Ghi chú kỹ thuật (dùng lại)

1. **Avalonia 12.1.2 clipboard API:** `DataObject`/`DataFormats` đã **deprecated** → dùng `DataTransfer` + `DataTransferItem` + `DataFormat` (namespace `Avalonia.Input`).
   - `DataFormat.CreateBytesPlatformFormat("image/png")` (không dùng `CreateBytesApplicationFormat` cho MIME — nó chỉ nhận `application/x-...` ASCII identifier, `image/png` bị reject).
   - `DataTransferItem.Create(fmt, bytes)` / `DataTransferItem.CreateText(text)`.
   - `IClipboard.SetDataAsync(dt)` (trả `Task`, gọi `.GetAwaiter().GetResult()`).
2. **Lấy `IClipboard`:** `TopLevel.Clipboard` (`Window.Clipboard`, vì `Window` kế thừa `TopLevel`). Không có `Application.Current.Clipboard`.
3. **MIME `image/png`** là chuẩn để các app khác (trình duyệt, GIMP, Discord) nhận ảnh khi dán.
