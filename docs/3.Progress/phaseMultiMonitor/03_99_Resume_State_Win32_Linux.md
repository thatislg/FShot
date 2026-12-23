# Resume State — Windows & Linux (`v1.1.0` Multi-Monitor & Per-Screen DPI)

---

## Bối cảnh

- **macOS (`FShot.MacOS.slnf`)** đã hoàn tất toàn bộ tính năng Multi-Monitor Screen Picker, Per-Screen DPI, `PermissionGuideWindow` và vượt qua **570/570 tests**.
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

## 2. Checklist cần sửa trên **Windows** (`FShot.Platform.Win32`)

- [ ] **`src/FShot.Platform.Win32/Screen/ScreenEnumeration.fs`** (quanh dòng 101):
  - Điền `PhysicalBounds = physRect` (chính xác `rcMonitor` từ `GetMonitorInfo`).
  - Tính `VirtualBounds = physRect / scale` (Logical DIP theo `GetDpiForMonitor`).
  - `getScreenContainingPoint` (cho `GetCursorPos`): so khớp với **`s.PhysicalBounds`** thay vì `s.VirtualBounds`.
- [ ] **`src/FShot.Platform.Win32/Capture/GraphicsCapture.fs`** (dòng 157):
  - Dùng `screen.PhysicalBounds` khi gọi `BitBlt` (bỏ nhân `VirtualBounds * scale`).
  - Triển khai `CaptureAllScreensAsync()`.
- [ ] **`src/FShot.Platform.Win32/Capture/WgcCaptureService.fs`** (dòng 115):
  - Dùng `screen.PhysicalBounds` cho kích thước texture D3D11.
  - Triển khai `CaptureAllScreensAsync()`.
- [ ] **`src/FShot.Platform.Win32/Capture/CompositeCaptureService.fs`** (dòng 81):
  - Ủy quyền `CaptureAllScreensAsync()` cho backend đang chọn.
- [ ] **`src/FShot.Platform.Win32/Overlay/Win32OverlayPositioner.fs`** (nếu có):
  - Dùng `physicalBounds` trực tiếp cho `SetWindowPos` (tránh nhân đôi `scale`).
- [ ] Chạy kiểm tra trên Windows:
  ```powershell
  dotnet test FShot.sln -c Release
  ```

---

## 3. Checklist cần sửa trên **Linux** (`FShot.Platform.Linux`)

- [ ] **`src/FShot.Platform.Linux/X11/X11ScreenEnumerator.fs`** (quanh dòng 117):
  - Lưu `XRRMonitorInfo` vào **`PhysicalBounds`** và `PhysicalBounds / scale` vào **`VirtualBounds`**.
  - Ưu tiên `Avalonia.Window.Screens` để lấy per-monitor `Scaling` khi GUI đang chạy (fallback `GDK_SCALE` / `Xft.dpi`).
  - Bổ sung `XQueryPointer` trong `TryGetScreenAtCursor()` và khớp với `PhysicalBounds`.
- [ ] **`src/FShot.Platform.Linux/X11/X11CaptureService.fs`** (dòng 122):
  - Dùng `screen.PhysicalBounds` cho `XGetImage`.
  - Triển khai `CaptureAllScreensAsync()`.
- [ ] **`src/FShot.Platform.Linux/X11/X11OverlayPositioner.fs`**:
  - Gửi ClientMessage EWMH `_NET_WM_FULLSCREEN_MONITORS` = `(k, k, k, k)` kèm `XMoveResizeWindow` theo `screen.PhysicalBounds`.
- [ ] **`src/FShot.Platform.Linux/Wayland/WaylandScreenEnumerator.fs`** (quanh dòng 110):
  - Lưu `AvaloniaScreenSnapshot.Bounds` vào **`PhysicalBounds`** và `Bounds / Scaling` vào **`VirtualBounds`**.
- [ ] **`src/FShot.Platform.Linux/Wayland/WaylandPortalCaptureService.fs`** (dòng 140):
  - Triển khai `CaptureAllScreensAsync()`: gọi `org.freedesktop.portal.Screenshot` đúng **1 lần**, sau đó cắt thành $N$ `CaptureResult`.
- [ ] **`src/FShot.Platform.Linux/Wayland/GrimFallbackCaptureService.fs`** (dòng 109):
  - Triển khai `CaptureAllScreensAsync()`.
- [ ] Cập nhật test khởi tạo `ScreenInfo` trong `tests/FShot.Platform.Linux.Tests/`:
  - `WaylandScreenSliceMapperTests.fs` (dòng 13)
  - `WaylandMultiMonitorCoordinatorTests.fs` (dòng 14)
  - `WaylandScreenEnumeratorTests.fs` (dòng 65, 115, 142, 143)
- [ ] Chạy kiểm tra trên Linux:
  ```bash
  xvfb-run -a dotnet test FShot.Linux.slnf -c Release
  ```

---

## 4. Lưu ý về CI/CD khi push `v1.1.0`

- `macos-build.yml` build & test **`FShot.MacOS.slnf`** → sẽ PASS bình thường.
- `ci.yml` và `release.yml` (Linux) chạy **`FShot.Linux.slnf`** → sẽ báo lỗi thiếu `PhysicalBounds` / `CaptureAllScreensAsync` cho đến khi hoàn tất Mục 3 ở trên.
