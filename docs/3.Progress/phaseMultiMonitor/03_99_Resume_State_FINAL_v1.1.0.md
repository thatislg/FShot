# Resume State (FINAL) — `v1.1.0` Multi-Monitor Screen Picker & Per-Screen DPI

- **Ngày đóng phase:** 2026-12-23
- **Phiên bản:** `v1.1.0` (đã gắn tag `v1.1.0` trỏ tới commit `27e83f1` trên `main`)
- **Trạng thái:** ✅ **HOÀN TẤT TRÊN CẢ 3 NỀN TẢNG (macOS, Windows, Linux)**

---

## 1. Tổng kết kết quả theo nền tảng

| Nền tảng | Solution / Project | Test Results | Trạng thái |
| :--- | :--- | :--- | :---: |
| **macOS** | `FShot.MacOS.slnf` | **570 / 570 PASS** | ✅ Hoàn tất & đã nghiệm thu |
| **Windows** | `FShot.Platform.Win32` + `FShot.UI` | **489 / 489 PASS** (Build Release 0 warning / 0 error) | ✅ Hoàn tất & chạy thực tế OK qua Visual Studio |
| **Linux** | `FShot.Linux.slnf` (`FShot.Platform.Linux`) | **532 / 532 PASS** (`Core` 276, `Skia` 24, `Linux` 61, `UI` 171) | ✅ Hoàn tất & đã cài thử `.deb` mượt mà |

---

## 2. Các commit chính của `v1.1.0`

- `2a54b45` — `feat: release v1.1.0 multi-monitor screen picker, per-screen DPI (macOS), and permission guide`
- `b368ab1` — `chore: ignore and untrack macOS build artifacts and .DS_Store`
- `48eabf4` — `fix(linux): add PhysicalBounds and CaptureAllScreensAsync for v1.1.0 CI compatibility`
- `544a2b1` — `feat(win32): implement v1.1.0 PhysicalBounds, CaptureAllScreensAsync, and qualify Avalonia Rect/Vector`
- `817ff26` — `docs(store): update Microsoft Store listing release notes for v1.1.0`
- `27e83f1` (tag `v1.1.0`) — `feat(linux): complete v1.1.0 X11 multi-monitor DPI, cursor lookup, and EWMH fullscreen monitors`

---

## 3. Hợp đồng & tính năng đã hoàn thiện

1. **Tầng dùng chung (`Core`, `Abstractions`, `Rendering.Skia`, `UI`, `Localization`):**
   - `ScreenInfo.PhysicalBounds` + `ScreenInfo.ComputePhysicalBounds` + `ContainsPhysical`.
   - `ICaptureService.CaptureAllScreensAsync` & `CaptureResult.LogicalSelectionToPhysical` tự suy $(s_x, s_y)$.
   - `AppConfig.MultiMonitorCaptureMode` (`"ask"` | `"cursor"`), `ScreenPickerLayout`, `ScreenPickerWindow`, `ShowPreCapturedOverlayAsync`.
   - Sửa dịch gốc `VirtualBounds` trong `SceneComposer.fs` / `DimmingRenderer.fs`, bỏ nhân đôi `* scale` trong `CaptureCanvas.axaml.fs`.
   - Cập nhật đa ngôn ngữ (`vi.json`, `en.json`, `ja.json`).
2. **macOS (`FShot.Platform.MacOS`):**
   - `MacScreenEnumerator`, `MacCaptureService` (tự hiệu chuẩn + song song), `MacOverlayWindowPositioner`, `PermissionGuideWindow`.
3. **Windows (`FShot.Platform.Win32`):**
   - `ScreenEnumeration.fs` (`PhysicalBounds` từ `rcMonitor`, `ContainsPhysical`), `GraphicsCapture.fs`, `WgcCaptureService.fs`, `CompositeCaptureService.fs`, `Win32OverlayPositioner.fs`.
   - Sửa xung đột namespace `Avalonia.Rect` / `Avalonia.Vector` cho Visual Studio.
4. **Linux (`FShot.Platform.Linux`):**
   - `X11ScreenEnumerator.fs`: ưu tiên per-monitor `Scaling` từ `Avalonia.Window.Screens`, `XQueryPointer` khớp `PhysicalBounds`, `XRRFreeMonitors`.
   - `X11CaptureService.fs`: dùng `screen.PhysicalBounds` trực tiếp cho `XGetImage`, `CaptureAllScreensAsync()`.
   - `X11OverlayPositioner.fs`: gửi ClientMessage EWMH `_NET_WM_FULLSCREEN_MONITORS` = `(k, k, k, k, 1)` kèm `XMoveResizeWindow`.
   - `WaylandScreenEnumerator.fs`, `WaylandPortalCaptureService.fs` (gọi Portal đúng 1 lần rồi slice), `GrimFallbackCaptureService.fs`.
   - Cập nhật `packaging/linux/desktop/org.fshot.FShot.metainfo.xml` thêm release `1.1.0`.

---

## 4. Lưu trữ (Archive)

Các file `03_01_Resume_State_Template.md` và `03_99_Resume_State_*.md` của từng task (`MM1.01`–`MM5.01`, `Win32_Linux`) đã được chuyển vào `docs/3.Progress/phaseMultiMonitor/Archive/`.

---

## 5. Ghi chú kỹ thuật & dọn dung lượng sau này (tùy chọn)

- Thư mục repo trên đĩa nặng chủ yếu do **build artifacts local (đã gitignore)**, không phải do ảnh PNG:
  - `tests/` (~3.9 GB) & `src/` (~2.0 GB): các thư mục `bin/Debug`, `bin/Release` copy native runtimes (SkiaSharp/HarfBuzzSharp/Avalonia) vào từng project → có thể dọn bằng `dotnet clean` hoặc xóa các thư mục `bin/`/`obj/`.
  - `packaging/linux/` (~500 MB): cache `.build` / output của AppImage (259 MB) và `.deb` (241 MB).
- Thư mục `.git` (~170 MB) do các commit cũ trước `b368ab1` từng lưu 3 file `.dmg` macOS (~48–50 MB/file) và thư mục `FShot.app` trong lịch sử git. Nếu muốn thu gọn `.git`, có thể dùng `git filter-repo` (cần cân nhắc kỹ vì sẽ viết lại lịch sử git).
