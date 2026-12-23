# Resume State — `MM1.01`

---

## Thông tin Session

- **Task vừa hoàn thành:** `MM1.01` — Bổ sung `PhysicalBounds: Rect` vào `ScreenInfo`
- **Trạng thái:** `DONE`
- **Task tiếp theo:** `MM1.02` — Cập nhật `LogicalSelectionToPhysical` $(s_x, s_y)$ & hợp đồng `CaptureAllScreensAsync`
- **File cần đọc ở session mới:**
  - `docs/3.Progress/phaseMultiMonitor/03_00_MultiMonitor_MacOS_Progress_Overview.md` (mục `MM1.02`)
  - `src/FShot.Core/Domain/Capture.fs`
  - `src/FShot.Platform.Common/Capture/StubCaptureService.fs`
  - `tests/FShot.Core.Tests/Domain/CaptureTests.fs`
  - `tests/FShot.UI.Tests/FakePlatformServices.fs`

---

## Tóm tắt Thay đổi

- **Files mới tạo:**
  - Không có.
- **Files đã sửa:**
  - `src/FShot.Platform.Abstractions/Screen/ScreenInfo.fs`: thêm field `PhysicalBounds: Rect`, static helper `ScreenInfo.ComputePhysicalBounds (virtualBounds, scaleFactor)`, cập nhật `PhysicalSize` ưu tiên `PhysicalBounds` nếu dương, và thêm `ContainsPhysical(point)`.
  - `src/FShot.Platform.MacOS/Screen/MacScreenEnumerator.fs`: điền `PhysicalBounds = ScreenInfo.ComputePhysicalBounds bounds scale` (tối thiểu để build xanh; test chi tiết ở `MM2.01`).
  - `tests/FShot.Platform.MacOS.Tests/MacNotchLayoutHelperTests.fs`: điền `PhysicalBounds`.
  - `tests/FShot.Platform.MacOS.Tests/MacCaptureServiceTests.fs`: điền `PhysicalBounds`.
  - `tests/FShot.Platform.MacOS.Tests/MacOverlayCoordinatorTests.fs`: điền `PhysicalBounds`.
  - `tests/FShot.Platform.MacOS.Tests/MacScreenEnumeratorTests.fs`: điền `PhysicalBounds`.
  - `tests/FShot.UI.Tests/FakePlatformServices.fs`: điền `PhysicalBounds`.
- **Ảnh hưởng chữ ký dùng chung tới Windows/Linux (ghi nhận để cập nhật phase sau):**
  - `ScreenInfo` có field mới bắt buộc `PhysicalBounds: Rect`. Các file sau sẽ cần cập nhật ở phase Windows/Linux:
    - `src/FShot.Platform.Win32/Screen/ScreenEnumeration.fs`
    - `src/FShot.Platform.Linux/X11/X11ScreenEnumerator.fs`
    - `src/FShot.Platform.Linux/Wayland/WaylandScreenEnumerator.fs`
    - `tests/FShot.Platform.Linux.Tests/WaylandScreenSliceMapperTests.fs`
    - `tests/FShot.Platform.Linux.Tests/WaylandMultiMonitorCoordinatorTests.fs`
    - `tests/FShot.Platform.Linux.Tests/WaylandScreenEnumeratorTests.fs`

---

## Kết quả Build & Test

- `dotnet build src/FShot.Platform.Abstractions/FShot.Platform.Abstractions.fsproj --no-restore -m:1 --disable-build-servers`: **PASS** (0 Warnings, 0 Errors)
- `dotnet build FShot.MacOS.slnf -c Release --no-restore -m:1 --disable-build-servers -p:UsedAvaloniaProducts=`: **PASS** (0 Errors, 1 warning sẵn có ở `FShot.UI.Tests/Program.fs`)
- `dotnet test tests/FShot.Platform.MacOS.Tests/FShot.Platform.MacOS.Tests.fsproj -c Release --no-build --no-restore`: **PASS** (94/94 passed, 0 failed)

---

## Lưu ý / Quyết định Cần Nhớ Cho Session Sau

- Dùng `/Users/lmo1720/.dotnet/dotnet` (SDK `8.0.425`) vì `dotnet` mặc định trên PATH là SDK 10.
- Khi build bên trong sandbox trên macOS, thêm `-m:1 --disable-build-servers -p:UsedAvaloniaProducts=` để tránh lỗi MSBuild server / Avalonia telemetry ghi vào `~/Library/Application Support`.
- Bản build `Debug` của `FShot.UI` hiện có lỗi `WithDeveloperTools` chưa rõ cấu hình (sẵn có), bản `Release` build bình thường.
- Chạy `dotnet test` cần `BypassSandbox: true` vì VSTest kết nối testhost qua localhost socket.
