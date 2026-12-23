# Resume State — Windows & Linux (`v1.1.0` Multi-Monitor & Per-Screen DPI)

---

## Bối cảnh

- **macOS (`FShot.MacOS.slnf`)** đã hoàn tất toàn bộ tính năng Multi-Monitor Screen Picker, Per-Screen DPI, `PermissionGuideWindow` và vượt qua **570/570 tests**.
- **Windows (`FShot.Platform.Win32` + `FShot.UI`)** đã hoàn tất toàn bộ Mục 2, sửa xung đột namespace `Avalonia.Rect` / `Avalonia.Vector` cho Visual Studio, build Release **0 warning / 0 error** và vượt qua **489/489 tests** (`FShot.Core.Tests` 276, `FShot.Rendering.Skia.Tests` 24, `FShot.UI.Tests` 189).
- **Linux (`FShot.Platform.Linux`)** đã hoàn tất toàn bộ Mục 3 và vượt qua **532/532 tests** (`FShot.Core.Tests` 276, `FShot.Rendering.Skia.Tests` 24, `FShot.Platform.Linux.Tests` 61, `FShot.UI.Tests` 171).
- **Version đã được nâng đồng bộ lên `1.1.0`** trên cả 3 nền tảng:
  - `src/FShot.UI/FShot.UI.fsproj`: `1.1.0` / `1.1.0.0`
  - `FShot.Packaging/Package.appxmanifest`: `1.1.0.0`
  - `src/FShot.Platform.MacOS/MacBootstrapStub.fs`: `"1.1.0"`
  - `src/FShot.Platform.Linux/LinuxBootstrapStub.fs`: `"1.1.0"`
- **Tầng dùng chung (`FShot.Core`, `FShot.Platform.Abstractions`, `FShot.Rendering.Skia`, `FShot.UI`, `Localization`) đã xong sẵn** và đồng bộ hành vi cho cả 3 OS.
- File này liệt kê chính xác những chỗ cần cập nhật trực tiếp trên **Windows** và **Linux** để khớp hợp đồng mới của `v1.1.0`.

---

## 1. Hợp đồng dùng chung đã thay đổi ở `v1.1.0`

1. **`ScreenInfo`** (`src/FShot.Platform.Abstractions/Screen/ScreenInfo.fs`):
   - Thêm trường bắt buộc **`PhysicalBounds: Rect`** (pixel vật lý gốc của OS).
   - Có helper: `ScreenInfo.ComputePhysicalBounds (virtualBounds: Rect) (scaleFactor: ScaleFactor) : Rect`.
2. **`ICaptureService`** (`src/FShot.Core/Domain/Capture.fs`):
   - Thêm phương thức bắt buộc:
     ```fsharp
     abstract CaptureAllScreensAsync: unit -> Async<Result<CaptureResult list, CaptureError>>
     ```
   - `CaptureResult.LogicalSelectionToPhysical` đã tự suy tỷ lệ $(s_x, s_y) = (W_{\text{bmp}} / W_{\text{virt}}, H_{\text{bmp}} / H_{\text{virt}})$.
3. **`AppConfig` / `ConfigSnapshot`** (`src/FShot.Core/Domain/Config.fs`):
   - Thêm `MultiMonitorCaptureMode: string` (`"ask"` mặc định | `"cursor"`).

---

## 2. Checklist **Windows** (`FShot.Platform.Win32`) — ✅ Đã hoàn tất

- [x] **`src/FShot.Platform.Win32/Screen/ScreenEnumeration.fs`**:
  - Điền `PhysicalBounds = physRect` (chính xác `rcMonitor` từ `GetMonitorInfo`).
  - Tính `VirtualBounds = physRect / safeScale` (Logical DIP theo `GetDpiForMonitor`).
  - `getScreenContainingPoint` (cho `GetCursorPos`): so khớp với **`s.ContainsPhysical point`**.
- [x] **`src/FShot.Platform.Win32/Capture/GraphicsCapture.fs`**:
  - Dùng `screen.PhysicalBounds` khi gọi `BitBlt` (bỏ nhân `VirtualBounds * scale`).
  - Triển khai `CaptureAllScreensAsync()`.
- [x] **`src/FShot.Platform.Win32/Capture/WgcCaptureService.fs`**:
  - Dùng `screen.PhysicalSize` cho kích thước texture D3D11.
  - Triển khai `CaptureAllScreensAsync()`.
- [x] **`src/FShot.Platform.Win32/Capture/CompositeCaptureService.fs`**:
  - Tổng quát hóa `tryCapture` và ủy quyền `CaptureAllScreensAsync()` cho backend đang chọn.
- [x] **`src/FShot.Platform.Win32/Adapters/Win32OverlayPositioner.fs`**:
  - Đã dùng `physicalBounds` trực tiếp cho `SetWindowPos`.
- [x] **`src/FShot.UI/SkiaCanvas/CaptureCanvas.axaml.fs` & `src/FShot.UI/Windows/ScreenPickerWindow.axaml.fs`**:
  - Bổ sung tiền tố tường minh `Avalonia.Rect` / `Avalonia.Vector` để tránh xung đột với `FShot.Core.Geometry` trong Visual Studio.
- [x] Đã kiểm tra trên Windows:
  - Build `FShot.Platform.Win32` & `FShot.UI` (`Release`): **0 Warning(s), 0 Error(s)**.
  - Tests: `FShot.Core.Tests` **276/276**, `FShot.Rendering.Skia.Tests` **24/24**, `FShot.UI.Tests` **189/189** (**489/489 passed**).
  - Tạo bộ cài / chạy thực tế qua Visual Studio: **OK**.

---

## 3. Checklist **Linux** (`FShot.Platform.Linux`) — ✅ Đã hoàn tất

- [x] **`src/FShot.Platform.Linux/X11/X11ScreenEnumerator.fs`**:
  - Lưu `XRRMonitorInfo` vào **`PhysicalBounds`** và `PhysicalBounds / scale` vào **`VirtualBounds`**.
  - Ưu tiên `Avalonia.Window.Screens` để lấy per-monitor `Scaling` khi GUI đang chạy (fallback `GDK_SCALE` / `QT_SCALE_FACTOR` / `Xft.dpi`).
  - Bổ sung `XQueryPointer` trong `TryGetScreenAtCursor()` và khớp với `PhysicalBounds` (`s.ContainsPhysical`).
  - Giải phóng bộ nhớ `XRRFreeMonitors` trong khối `finally`.
- [x] **`src/FShot.Platform.Linux/X11/X11CaptureService.fs`**:
  - Dùng `screen.PhysicalBounds` trực tiếp cho `XGetImage` (fallback `ComputePhysicalBounds` nếu trống).
  - Triển khai `CaptureAllScreensAsync()` qua helper dùng chung `captureScreen`.
- [x] **`src/FShot.Platform.Linux/X11/X11OverlayPositioner.fs`**:
  - Gửi ClientMessage EWMH `_NET_WM_FULLSCREEN_MONITORS` = `(k, k, k, k)` kèm `XMoveResizeWindow` theo `screen.PhysicalBounds` (xác định chỉ số `k` từ `XRRGetMonitors`).
- [x] **`src/FShot.Platform.Linux/Wayland/WaylandScreenEnumerator.fs`**:
  - Lưu `AvaloniaScreenSnapshot.Bounds` vào **`PhysicalBounds`** và `Bounds / Scaling` vào **`VirtualBounds`**.
- [x] **`src/FShot.Platform.Linux/Wayland/WaylandPortalCaptureService.fs`**:
  - Triển khai `CaptureAllScreensAsync()`: gọi `org.freedesktop.portal.Screenshot` đúng **1 lần**, sau đó cắt thành $N$ `CaptureResult`.
- [x] **`src/FShot.Platform.Linux/Wayland/GrimFallbackCaptureService.fs`**:
  - Triển khai `CaptureAllScreensAsync()`.
- [x] Cập nhật test khởi tạo `ScreenInfo` trong `tests/FShot.Platform.Linux.Tests/`:
  - `WaylandScreenSliceMapperTests.fs`
  - `WaylandMultiMonitorCoordinatorTests.fs`
  - `WaylandScreenEnumeratorTests.fs`
- [x] Đã kiểm tra trên Linux (`~/.dotnet/dotnet test FShot.Linux.slnf -c Release --no-restore`):
  - `FShot.Core.Tests` **276/276**, `FShot.Rendering.Skia.Tests` **24/24**, `FShot.Platform.Linux.Tests` **61/61**, `FShot.UI.Tests` **171/171** (**532/532 passed**).
  - Ghi chú môi trường: máy dùng phiên Wayland (`DISPLAY` rỗng, không có `xvfb-run`); `/usr/bin/dotnet` là SDK 10.0.116 nên chạy với `~/.dotnet/dotnet` (SDK 8.0.428) theo `global.json`.

---

## 4. Lưu ý về CI/CD khi push `v1.1.0`

- `macos-build.yml` build & test **`FShot.MacOS.slnf`** → PASS.
- `ci.yml` và `release.yml` (Linux) chạy **`FShot.Linux.slnf`** → PASS (**532/532 tests**).
- Windows được build & đóng gói trực tiếp bằng **Visual Studio**.
