# Resume State — `MM3.04`

---

## Thông tin Session

- **Task vừa hoàn thành:** `MM3.04` — Sửa `drawAnnotation`, `ExecutePin` trên màn hình phụ & thêm regression test tọa độ
- **Trạng thái:** `DONE`
- **Task tiếp theo:** `MM4.01` — Tạo module thuần `ScreenPickerLayout` + unit tests
- **File cần đọc ở session mới:**
  - `docs/3.Progress/phaseMultiMonitor/03_00_MultiMonitor_MacOS_Progress_Overview.md` (mục `MM4.01`)
  - `src/FShot.UI/FShot.UI.fsproj`
  - `tests/FShot.UI.Tests/FShot.UI.Tests.fsproj`

---

## Tóm tắt Thay đổi

- **Files mới tạo:**
  - Không có.
- **Files đã sửa:**
  - `src/FShot.UI/SkiaCanvas/CaptureCanvas.axaml.fs`:
    - Tách module thuần `CaptureCanvasCoords` (`toVirtualPoint`, `toControlPoint`, `toControlRect`, `pinPosition`) dùng chung giữa `CaptureCanvas` và unit test.
    - Cập nhật `PencilPreview.buildGeometry` nhận hàm `toControl` thay cho `scale`.
    - Cập nhật `drawAnnotation` dùng `ToControlPoint` và đơn vị control-local DIP (bỏ toàn bộ `* scale`) cho tất cả công cụ: `Pencil`, `Line`, `Arrow`, `Rectangle`, `Circle`, `Marker`, `Pixelate`, `Text`, `Icon`, `Invert`, `CircleCounter`.
    - Cập nhật `ExecutePin` tính `logicalW`/`logicalH` và `PixelPoint` bằng `CaptureCanvasCoords.pinPosition` (macOS: `VirtualBounds.TopLeft + localDip`).
    - Giữ nguyên toàn bộ cơ chế `TextBox` / IME (`RootCanvas`, `hitTestBrush`, `innerBrush`, `if textBox.IsSome`).
  - `tests/FShot.UI.Tests/CaptureCanvasRegressionTests.fs`:
    - Bổ sung 4 regression test kiểm chứng vòng khép kín `Control DIP ↔ Virtual` trên màn phụ Retina 2.0 (`X=1920, Y=-240`), tự hiệu chuẩn khi viewport khác `VirtualBounds`, `LogicalSelectionToPhysical` với custom resolution (`2560×1440` trên `1680×1050`), và `CaptureCanvasCoords.pinPosition` cho macOS.
- **Ảnh hưởng chữ ký dùng chung tới Windows/Linux:**
  - Không có.

---

## Kết quả Build & Test

- `/Users/lmo1720/.dotnet/dotnet build tests/FShot.UI.Tests/FShot.UI.Tests.fsproj -c Release --no-restore -m:1 --disable-build-servers -p:UsedAvaloniaProducts=`: **PASS** (0 Errors; 1 warning FS0988 có sẵn tại `tests/FShot.UI.Tests/Program.fs`)
- `/Users/lmo1720/.dotnet/dotnet test tests/FShot.UI.Tests/FShot.UI.Tests.fsproj -c Release --no-build --no-restore -m:1 --disable-build-servers -p:UsedAvaloniaProducts= --filter FullyQualifiedName~CaptureCanvas`: **PASS** (Failed: 0, Passed: 5, Skipped: 0, Total: 5, Duration: 169 ms)

---

## Lưu ý / Quyết định Cần Nhớ Cho Session Sau

- Đã hoàn tất toàn bộ **Sub-Phase MM3 (`4/4`)**! Tiến độ tổng: **`10 / 16` (63%)**: **MM1 (3/3)**, **MM2 (3/3)**, **MM3 (4/4)**.
- Tiếp theo sang **Sub-Phase MM4**: bắt đầu với `MM4.01` (`ScreenPickerLayout.fs` + `ScreenPickerLayoutTests.fs`).
