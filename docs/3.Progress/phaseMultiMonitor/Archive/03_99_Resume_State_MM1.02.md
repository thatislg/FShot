# Resume State — `MM1.02`

---

## Thông tin Session

- **Task vừa hoàn thành:** `MM1.02` — Cập nhật `LogicalSelectionToPhysical` $(s_x, s_y)$ & hợp đồng `CaptureAllScreensAsync`
- **Trạng thái:** `DONE`
- **Task tiếp theo:** `MM1.03` — Bổ sung `MultiMonitorCaptureMode` vào `AppConfig` & `ConfigSnapshot`
- **File cần đọc ở session mới:**
  - `docs/3.Progress/phaseMultiMonitor/03_00_MultiMonitor_MacOS_Progress_Overview.md` (chỉ đọc mục `MM1.03`)
  - `src/FShot.Core/Domain/Config.fs`
  - `tests/FShot.Core.Tests/Domain/ConfigTests.fs`

---

## Tóm tắt Thay đổi

- **Files mới tạo:**
  - Không có.
- **Files đã sửa:**
  - `src/FShot.Core/Domain/Capture.fs`:
    - Cập nhật `CaptureResult.LogicalSelectionToPhysical` tự suy `(sx, sy)` từ `Width / VirtualBounds.Width` và `Height / VirtualBounds.Height` (fallback `ScaleFactor.Value` khi kích thước `<= 0`).
    - Thêm `abstract CaptureAllScreensAsync: unit -> Async<Result<CaptureResult list, CaptureError>>` vào `ICaptureService`.
  - `src/FShot.Platform.Common/Capture/StubCaptureService.fs`: cài đặt `CaptureAllScreensAsync` lặp qua `screens.GetScreens()` và gọi `CaptureScreenAsync`.
  - `src/FShot.Platform.MacOS/Capture/MacCaptureService.fs`: cài đặt tối thiểu `CaptureAllScreensAsync` bằng `Async.Parallel` (tái sử dụng `captureDisplay`) để `FShot.MacOS.slnf` biên dịch xanh (phần tự hiệu chuẩn scale & test chi tiết vẫn thuộc `MM2.02`).
  - `tests/FShot.Core.Tests/Domain/CaptureTests.fs`: thêm unit test cho màn hình phụ tọa độ âm `Y = -240` với fractional scale (`1.25`, `1.5`, `1.75`, `2.0`), độ phân giải custom bất đối xứng (`2560×1440` trên `1680×1050`), và fallback `ScaleFactor` khi `Width = 0` hoặc `Height = 0`.
- **Ảnh hưởng chữ ký dùng chung tới Windows/Linux (ghi nhận để cập nhật phase sau):**
  - `ICaptureService` có method mới bắt buộc `CaptureAllScreensAsync: unit -> Async<Result<CaptureResult list, CaptureError>>`. Các file sau sẽ cần cập nhật ở phase Windows/Linux:
    - `src/FShot.Platform.Win32/Capture/CompositeCaptureService.fs`
    - `src/FShot.Platform.Win32/Capture/GraphicsCapture.fs`
    - `src/FShot.Platform.Win32/Capture/WgcCaptureService.fs`
    - `src/FShot.Platform.Linux/X11/X11CaptureService.fs`
    - `src/FShot.Platform.Linux/Wayland/GrimFallbackCaptureService.fs`
    - `src/FShot.Platform.Linux/Wayland/WaylandPortalCaptureService.fs`

---

## Kết quả Build & Test

- `/Users/lmo1720/.dotnet/dotnet build FShot.MacOS.slnf -c Release --no-restore -m:1 --disable-build-servers -p:UsedAvaloniaProducts=`: **PASS** (0 Errors, 1 warning sẵn có ở `tests/FShot.UI.Tests/Program.fs`)
- `/Users/lmo1720/.dotnet/dotnet test tests/FShot.Core.Tests/FShot.Core.Tests.fsproj -c Release --no-build --no-restore`: **PASS** (269/269 passed, 0 failed)

---

## Lưu ý / Quyết định Cần Nhớ Cho Session Sau

- Dùng `/Users/lmo1720/.dotnet/dotnet` (SDK `8.0.425`) vì `dotnet` mặc định trên PATH là SDK 10.
- Khi build bên trong sandbox trên macOS, thêm `-m:1 --disable-build-servers -p:UsedAvaloniaProducts=`.
- Chạy `dotnet test` cần `BypassSandbox: true` vì VSTest kết nối testhost qua localhost socket.
