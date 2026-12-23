# Resume State — `MM3.02`

---

## Thông tin Session

- **Task vừa hoàn thành:** `MM3.02` — Nâng cấp `CaptureOverlayWindow` hỗ trợ `ShowPreCapturedOverlayAsync` & bám `ClientSize`
- **Trạng thái:** `DONE`
- **Task tiếp theo:** `MM3.03` — Chuẩn hóa hệ tọa độ & bỏ nhân đôi `* scale` trên `CaptureCanvas` (phần khung chọn, dimming, toolbar, badge)
- **File cần đọc ở session mới:**
  - `docs/3.Progress/phaseMultiMonitor/03_00_MultiMonitor_MacOS_Progress_Overview.md` (mục `MM3.03`)
  - `src/FShot.UI/SkiaCanvas/CaptureCanvas.axaml.fs`

---

## Tóm tắt Thay đổi

- **Files mới tạo:**
  - Không có.
- **Files đã sửa:**
  - `src/FShot.UI/Windows/CaptureOverlayWindow.axaml.fs`:
    - Thêm property `TargetScreen: ScreenInfo option`.
    - Thêm `SyncCanvasToClientSize()` gắn vào `this.Resized` và gọi sau `ApplyVirtualBounds` để `RootCanvas` / `CaptureCanvas` bám khít `this.ClientSize` thực tế của OS.
    - Thêm `ShowPreCapturedOverlayAsync(screen: ScreenInfo, captureResult: CaptureResult)` mở overlay 0ms từ ảnh đóng băng, truyền thẳng `screen.PhysicalBounds` (không đoán `bounds * captureResult.ScaleFactor` ở tầng UI).
    - Refactor `ShowOverlayAsync()` tái sử dụng `ShowPreCapturedOverlayAsync`.
- **Ảnh hưởng chữ ký dùng chung tới Windows/Linux:**
  - Không có.

---

## Kết quả Build & Test

- `/Users/lmo1720/.dotnet/dotnet build src/FShot.UI/FShot.UI.fsproj -c Release --no-restore -m:1 --disable-build-servers -p:UsedAvaloniaProducts=`: **PASS** (0 Warnings, 0 Errors)

---

## Lưu ý / Quyết định Cần Nhớ Cho Session Sau

- Đã đi được đúng **50% (`8 / 16`)**: **MM1 (3/3)**, **MM2 (3/3)**, **MM3 (2/4)**.
- `MM3.03` và `MM3.04` là hai task quan trọng nhất của `CaptureCanvas.axaml.fs` — hãy nhớ giữ nguyên cơ chế `TextBox` / IME (`RootCanvas`, `hitTestBrush`, `innerBrush`, `if textBox.IsSome`).
