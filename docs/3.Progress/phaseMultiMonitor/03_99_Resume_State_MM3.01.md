# Resume State — `MM3.01`

---

## Thông tin Session

- **Task vừa hoàn thành:** `MM3.01` — Sửa dịch gốc `VirtualBounds` trong `SceneComposer.fs` & `DimmingRenderer.fs`
- **Trạng thái:** `DONE`
- **Task tiếp theo:** `MM3.02` — Nâng cấp `CaptureOverlayWindow` hỗ trợ `ShowPreCapturedOverlayAsync` & bám `ClientSize`
- **File cần đọc ở session mới:**
  - `docs/3.Progress/phaseMultiMonitor/03_00_MultiMonitor_MacOS_Progress_Overview.md` (mục `MM3.02`)
  - `src/FShot.UI/Windows/CaptureOverlayWindow.axaml.fs`

---

## Tóm tắt Thay đổi

- **Files mới tạo:**
  - Không có.
- **Files đã sửa:**
  - `src/FShot.Rendering.Skia/Renderers/DimmingRenderer.fs`: vẽ `screenRect` từ `(0, 0)` theo kích thước bitmap (fallback `VirtualBounds * ScaleFactor`) và tính `selectionRect` bằng `captureResult.LogicalSelectionToPhysical selectionBounds`.
  - `src/FShot.Rendering.Skia/Renderers/SceneComposer.fs`:
    - Thêm `actualScales` suy `(sx, sy)` từ `Width / VirtualBounds.Width`, `Height / VirtualBounds.Height` (fallback `ScaleFactor.Value`).
    - Thêm `applyAnnotationTransform` dịch gốc `(-VirtualBounds.X * s, -VirtualBounds.Y * s)` và bù `canvas.Scale(sx / s, sy / s)` khi `sx` hoặc `sy` khác `s`.
    - Cập nhật `renderSelectionBorder`, `renderSelectionHandles`, `renderOverlay`, và `renderExport` dùng tọa độ đã trừ gốc `VirtualBounds` theo `(sx, sy)`.
  - `tests/FShot.Rendering.Skia.Tests/Tests.fs`: thêm test `renderExport` trên màn hình phụ (`VirtualBounds.X = 1920, Y = -240, Scale = 2.0`) và test bù tỷ lệ bất đối xứng (`sx = 2.0, sy = 1.0`).
- **Ảnh hưởng chữ ký dùng chung tới Windows/Linux:**
  - Không có (sửa nội bộ renderer dùng chung cho mọi nền tảng).

---

## Kết quả Build & Test

- `/Users/lmo1720/.dotnet/dotnet build tests/FShot.Rendering.Skia.Tests/FShot.Rendering.Skia.Tests.fsproj -c Release --no-restore -m:1 --disable-build-servers -p:UsedAvaloniaProducts=`: **PASS** (0 Warnings, 0 Errors)
- `/Users/lmo1720/.dotnet/dotnet test tests/FShot.Rendering.Skia.Tests/FShot.Rendering.Skia.Tests.fsproj -c Release --no-build --no-restore`: **PASS** (24/24 passed, 0 failed)

---

## Lưu ý / Quyết định Cần Nhớ Cho Session Sau

- Đã hoàn thành **7 / 16 (44%)**: **MM1 (3/3)**, **MM2 (3/3)**, **MM3 (1/4)**.
- Tiếp theo là `MM3.02` (`CaptureOverlayWindow.axaml.fs`), sau đó `MM3.03` và `MM3.04` (`CaptureCanvas.axaml.fs` + regression tests).
