# Resume State — `MM2.01–MM2.03` (Sub-Phase MM2 Hoàn tất)

---

## Thông tin Session

- **Tasks vừa hoàn thành:** `MM2.01`, `MM2.02`, `MM2.03` — Sub-Phase MM2 (`macOS Platform Layer`)
- **Trạng thái:** `DONE`
- **Task tiếp theo:** `MM3.01` — Sửa dịch gốc `VirtualBounds` trong `SceneComposer.fs` & `DimmingRenderer.fs`
- **File cần đọc ở session mới:**
  - `docs/3.Progress/phaseMultiMonitor/03_00_MultiMonitor_MacOS_Progress_Overview.md` (mục `MM3.01`)
  - `src/FShot.Rendering.Skia/Renderers/SceneComposer.fs`
  - `src/FShot.Rendering.Skia/Renderers/DimmingRenderer.fs`
  - `tests/FShot.Rendering.Skia.Tests/Tests.fs`

---

## Tóm tắt Thay đổi

- **Files mới tạo:**
  - Không có.
- **Files đã sửa:**
  - `src/FShot.Platform.MacOS/Screen/MacScreenEnumerator.fs` (`MM2.01`): giữ `VirtualBounds` = Top-Left logical points từ `CGDisplayBounds`, `ScaleFactor` từ `NSScreen.backingScaleFactor`, và điền `PhysicalBounds = ScreenInfo.ComputePhysicalBounds bounds scale`.
  - `tests/FShot.Platform.MacOS.Tests/MacScreenEnumeratorTests.fs` (`MM2.01`): kiểm tra `PhysicalBounds` cho cả màn hình live lẫn màn hình Retina / tọa độ âm / fractional scale.
  - `src/FShot.Platform.MacOS/Capture/MacCaptureService.fs` (`MM2.02`): thêm `computeCalibratedScale` (`float outW / detail.Info.VirtualBounds.Width`) và gom khởi tạo `CaptureResult` vào `buildResult` cho cả lần chụp đầu lẫn nhánh retry `CaptureErrBufferTooSmall`; `CaptureAllScreensAsync` chạy song song bằng `Async.Parallel`.
  - `tests/FShot.Platform.MacOS.Tests/MacCaptureServiceTests.fs` (`MM2.02`): thêm test tự hiệu chuẩn `ScaleFactor` trên retry và test lỗi headless/permission cho `CaptureAllScreensAsync`.
  - `src/FShot.Platform.MacOS/Overlay/MacOverlayWindowPositioner.fs` (`MM2.03`): đặt `makeKey = true` khi gọi `runApply` trong `ApplyVirtualBounds` để overlay đơn màn hình đích luôn nhận keyboard focus ngay cả khi con trỏ chuột đang ở màn hình khác (giữ nguyên `MacOverlayWindowHelpers.shouldMakeKey` và chữ ký constructor để tương thích `MacOverlayCoordinator`).
  - `tests/FShot.Platform.MacOS.Tests/MacOverlayWindowPositionerTests.fs` (`MM2.03`): thêm test xác nhận `makeKey = true` cho màn hình phụ tọa độ âm khi chuột đang ở màn chính.
- **Ảnh hưởng chữ ký dùng chung tới Windows/Linux:**
  - Không có.

---

## Kết quả Build & Test

- `/Users/lmo1720/.dotnet/dotnet build tests/FShot.Platform.MacOS.Tests/FShot.Platform.MacOS.Tests.fsproj -c Release --no-restore -m:1 --disable-build-servers -p:UsedAvaloniaProducts=`: **PASS** (0 Warnings, 0 Errors)
- `/Users/lmo1720/.dotnet/dotnet test tests/FShot.Platform.MacOS.Tests/FShot.Platform.MacOS.Tests.fsproj -c Release --no-build --no-restore`: **PASS** (99/99 passed, 0 failed)

---

## Lưu ý / Quyết định Cần Nhớ Cho Session Sau

- Sub-Phase **MM1 (3/3)** và **MM2 (3/3)** đều đã hoàn thành (**6/16**, 38%).
- Tiếp theo là Sub-Phase **MM3 — Skia & CaptureCanvas DPI** bắt đầu từ `MM3.01`.
