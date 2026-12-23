# Resume State — `MM3.03`

---

## Thông tin Session

- **Task vừa hoàn thành:** `MM3.03` — Chuẩn hóa hệ tọa độ & bỏ nhân đôi `* scale` trên `CaptureCanvas` (phần khung chọn, dimming, toolbar, badge)
- **Trạng thái:** `DONE`
- **Task tiếp theo:** `MM3.04` — Sửa `drawAnnotation`, `ExecutePin` trên màn hình phụ & thêm regression test tọa độ
- **File cần đọc ở session mới:**
  - `docs/3.Progress/phaseMultiMonitor/03_00_MultiMonitor_MacOS_Progress_Overview.md` (mục `MM3.04`)
  - `src/FShot.UI/SkiaCanvas/CaptureCanvas.axaml.fs`
  - `tests/FShot.UI.Tests/CaptureCanvasRegressionTests.fs`

---

## Tóm tắt Thay đổi

- **Files mới tạo:**
  - Không có.
- **Files đã sửa:**
  - `src/FShot.UI/SkiaCanvas/CaptureCanvas.axaml.fs`:
    - Cập nhật `ToVirtualPoint`, `ToControlPoint`, `ToControlRect` theo mô hình tự hiệu chuẩn 3 tầng (`Viewport DIP` ↔ `VirtualBounds`), kèm guard `viewW > 0.0 && offset.Width > 0.0` fallback về `1.0`.
    - Bỏ `Toolbar.physicalRect` và tham số `scale` thừa ở `Toolbar.choosePlacement` và `Toolbar.bounds`, cập nhật 5 call sites trong `CaptureCanvas.axaml.fs` (`OnPointerPressed`, `RenderTooltip`, `ToolbarTargetAt`, `RenderToolbar`).
    - Xóa toàn bộ phép nhân thừa `* scale` trên `Avalonia.DrawingContext` tại `RenderDimming`, `RenderSelectionOverlay` (kể cả clamp handle pins theo kích thước viewport control-local), `RenderGeometryBadge`, `RenderSelectedAnnotation`, `SelectionCenterPoint`, và `clipRect` trong `Render`.
    - Giữ nguyên cơ chế `TextBox` / IME (`RootCanvas`, `hitTestBrush`, `innerBrush`, `if textBox.IsSome`).
- **Ảnh hưởng chữ ký dùng chung tới Windows/Linux:**
  - Không có (các hàm `Toolbar.*` chỉ dùng nội bộ trong `CaptureCanvas.axaml.fs`).

---

## Kết quả Build & Test

- `/Users/lmo1720/.dotnet/dotnet build src/FShot.UI/FShot.UI.fsproj -c Release --no-restore -m:1 --disable-build-servers -p:UsedAvaloniaProducts=`: **PASS** (0 Warnings, 0 Errors)
- `/Users/lmo1720/.dotnet/dotnet test tests/FShot.UI.Tests/FShot.UI.Tests.fsproj -c Release --no-build --no-restore -m:1 --disable-build-servers -p:UsedAvaloniaProducts= --filter FullyQualifiedName~CaptureCanvas`: **PASS** (Failed: 0, Passed: 1, Skipped: 0, Total: 1)

---

## Lưu ý / Quyết định Cần Nhớ Cho Session Sau

- Đã đi được **56% (`9 / 16`)**: **MM1 (3/3)**, **MM2 (3/3)**, **MM3 (3/4)**.
- Trong `MM3.04`:
  - Cập nhật `drawAnnotation` và `PencilPreview` dùng `ToControlPoint` và bỏ nhân đôi `* scale`.
  - Cập nhật `ExecutePin` tính `PixelPoint` theo `ScreenInfo` màn hình đích (macOS: `VirtualBounds.TopLeft + localDip`).
  - Giữ nguyên cơ chế `TextBox` / IME.
  - Thêm regression test trong `tests/FShot.UI.Tests/CaptureCanvasRegressionTests.fs` cho vòng khép kín `Control DIP → Virtual → Control DIP` và `Virtual → Physical Crop` ở `Scale = 2.0`, `VirtualBounds.X = 1920`, custom resolution.
