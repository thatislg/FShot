# ISSUE — Save Dialog bị chìm dưới Overlay trên KDE Wayland (`Topmost = true`)

> Trạng thái: **ĐÃ SỬA (RESOLVED)** — build xanh; chờ verify runtime trên máy KDE Wayland thật.
> Ngày phát hiện & xử lý: 2026-12-19.
> Liên quan: `CaptureCanvas.axaml.fs`, `CaptureOverlayWindow.axaml.fs`, `03_05_Issue_WaylandScreenEnumerator_FS0039.md`.
> Log phân tích: `~/.local/state/FShot/logs/FShot_Current.log` (phiên test ~18 giây, dòng `#L6898-L6978`).

---

## 1. Bối cảnh & Triệu chứng

- UI đã chạy được trên máy thật **KDE Plasma Wayland** (tray icon, overlay, notification OK).
- Người dùng kéo vùng chọn `822×658`, bấm nút **Save** trên thanh công cụ **tổng cộng 5 lần** vì không thấy gì hiện ra, rồi bấm Cancel + `Esc` thoát.
- Từ log (`11:14:16.695`):
  1. `SaveAction` đã render xong ảnh `822×658` và gọi mở hộp thoại **Save File** của KDE (cửa sổ F-Shot nháy `Deactivated` ở dòng `6929`).
  2. **Nguyên nhân gốc:** `CaptureOverlayWindow` đang giữ `Topmost = true` phủ kín `1920×1080`, nên KWin đặt **cả 5 hộp thoại Save File nằm chìm hoàn toàn phía dưới lớp Overlay** → người dùng không thấy để bấm lưu.

---

## 2. Phân tích nguyên nhân gốc

1. **`Topmost` xung đột với hộp thoại hệ thống:**
   - `CaptureOverlayWindow.ConfigureOverlayWindow()` đặt `this.Topmost <- true` (borderless, phủ toàn virtual screen).
   - Khi gọi `SaveFilePickerAsync`, dialog KDE mở từ `StorageProvider` nhưng bị overlay `Topmost` che khuất (z-order thấp hơn).
2. **Re-entry (bấm liên tục):**
   - `ExecuteStartExport` không có cờ chặn → mỗi lần bấm Save lại tạo thêm một dialog `SaveFilePickerAsync`, dẫn tới 5 dialog chồng nhau (đều bị chìm).

---

## 3. Giải pháp đã thực thi

File: `src/FShot.UI/SkiaCanvas/CaptureCanvas.axaml.fs`

### 3.1. Chặn re-entry
- Thêm `let mutable exportInProgress = false`.
- `ExecuteStartExport` kiểm tra cờ trước khi gọi `ExecuteStartExportCore`:
  ```fsharp
  member private this.ExecuteStartExport(target: ExportTarget) =
      if exportInProgress then
          FShotLog.write "[CaptureCanvas] Export already in progress; ignoring duplicate Save request"
      else
          exportInProgress <- true
          this.ExecuteStartExportCore(target)
  ```
- Cờ được reset `<- false` ở cuối nhánh thành công (sau `match target`) và trong nhánh `with ex ->`.

### 3.2. Hạ `Topmost` + ẩn overlay trước khi mở Save dialog
- Thêm helper tìm cửa sổ overlay cha:
  ```fsharp
  member private this.OverlayWindow() : Window option = ...
  ```
- Trong nhánh `SaveToFile None` (fallback Save As), **trước** `SaveFilePickerAsync`:
  ```fsharp
  let overlayWin = this.OverlayWindow()
  let restoreOverlay () =
      overlayWin |> Option.iter (fun w ->
          w.Topmost <- true
          w.IsVisible <- true
          w.Activate() |> ignore)
  overlayWin |> Option.iter (fun w ->
      w.Topmost <- false
      w.IsVisible <- false)
  ```

### 3.3. Khôi phục overlay sau khi xong
- **Bấm Cancel** trong dialog → `restoreOverlay()` rồi `Dispatch(ExportCompleted false)` → hiện lại overlay kèm vùng chọn cũ để vẽ tiếp.
- **Lưu thành công** → `restoreOverlay()` rồi `afterSave(...)` → overlay khôi phục, sau đó `CloseAfterExport` xử lý như bình thường.

---

## 4. Kết quả build

```
Build succeeded. 0 Error(s)
```
- Lệnh: `~/.dotnet/dotnet build FShot.Linux.slnf --no-restore -v m -m:1 -nodeReuse:false`
- 3 cảnh báo pre-existing (không liên quan): 2× `NU1900` (mạng block khi lấy vulnerability data) + 1× `FS0988` (test project `FShot.UI.Tests` empty main).

---

## 5. Ghi chú kỹ thuật (dùng lại)

1. **F# không hỗ trợ `try ... with ... finally`** trong `async { }` — dùng `try/with` và reset cờ thủ công ở cả nhánh thành công lẫn nhánh lỗi.
2. **Build trong sandbox:** dùng `~/.dotnet/dotnet` (SDK 8.0.428); thêm `-m:1 -nodeReuse:false`; `--no-restore` nếu đã restore. `dotnet` hệ thống trỏ SDK 10.0.116 → không thỏa `global.json` 8.0.425.
3. **Overlay window:** cần tìm qua `TopLevel.GetTopLevel(this)` / `this.VisualRoot` (không có tham chiếu trực tiếp từ `CaptureCanvas`).

---

## 6. Việc cần làm tiếp

1. **Verify runtime trên KDE Wayland thật:** kéo chọn → Save → dialog KDE phải nổi lên trên cùng; bấm Cancel quay lại overlay đúng vùng chọn cũ.
2. Nếu `Topmost <- false` gây nháy khó chịu, cân nhắc chỉ ẩn (`IsVisible <- false`) mà giữ `Topmost`, hoặc dùng `BeginInvoke` trễ để dialog kịp mở trước khi overlay ẩn.
