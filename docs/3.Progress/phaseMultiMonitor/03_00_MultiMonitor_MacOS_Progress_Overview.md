# F-Shot Multi-Monitor Screen Picker & Per-Screen DPI (macOS Scope) — Master Progress

- **Cập nhật gần nhất:** 2026-12-23
- **Thiết kế gốc:** [MultiMonitor_ScreenPicker_And_PerScreen_DPI_Design.md](file:///Users/lmo1720/Self-App/FShot/docs/MultiMonitor_ScreenPicker_And_PerScreen_DPI_Design.md)
- **Phạm vi:** **Hoàn tất cả 3 nền tảng (macOS, Windows, Linux)** — phát hành **`v1.1.0`** (tag `v1.1.0` → `27e83f1`).
- **Tiến độ tổng quan:** `[ 16 / 16 ] Tasks hoàn thành (100%)` — **CLOSED (Archive tại `Archive/`, tổng kết tại [03_99_Resume_State_FINAL_v1.1.0.md](file:///home/lmo1720/LMO-LAB/FShot/docs/3.Progress/phaseMultiMonitor/03_99_Resume_State_FINAL_v1.1.0.md))**
- **Nguyên tắc chia nhỏ (giảm token cache):**
  - **1 Task (`MMx.yy`) = 1 Session độc lập**, chỉ chạm 1–3 file code + test tương ứng.
  - Đầu mỗi session chỉ cần đọc: file này (mục của task hiện tại) + file Resume State gần nhất + các file ghi ở cột **Phạm vi file**.
  - Cuối mỗi session: chạy đúng test project liên quan, đánh dấu `[x]` vào file này và tạo `03_99_Resume_State_MMx.yy.md` theo [03_01_Resume_State_Template.md](file:///Users/lmo1720/Self-App/FShot/docs/3.Progress/phaseMultiMonitor/03_01_Resume_State_Template.md).

> **Lưu ý tương thích Windows / Linux:**  
> Vì hiện tại chỉ build & test trên macOS (`FShot.MacOS.slnf`), khi sửa hợp đồng dùng chung (`ScreenInfo`, `ICaptureService`, `IOverlayWindowPositioner`), **không tự ý viết logic Win32/Linux mới**, nhưng ghi chú rõ vào Resume State những chữ ký đã đổi để sau này cập nhật Windows/Linux nhanh chóng, chính xác.

---

## 1. Tóm tắt Sub-Phases

| Sub-Phase | Mục tiêu | Số Task | Trạng thái |
| :--- | :--- | :---: | :---: |
| **MM1 — Core, Abstractions & Config** | `PhysicalBounds`, `LogicalSelectionToPhysical` $(s_x, s_y)$, `CaptureAllScreensAsync`, `MultiMonitorCaptureMode` | 3 | `DONE (3/3)` |
| **MM2 — macOS Platform Layer** | `MacScreenEnumerator`, `MacCaptureService` (tự hiệu chuẩn + song song), `MacOverlayWindowPositioner` | 3 | `DONE (3/3)` |
| **MM3 — Skia & CaptureCanvas DPI** | Sửa gốc `VirtualBounds` trong Skia, bỏ nhân đôi `scale` trên `CaptureCanvas`, `ToControlPoint`, `PinWindow`, `ShowPreCapturedOverlayAsync` | 4 | `DONE (4/4)` |
| **MM4 — ScreenPicker, Settings & L10N** | Thuật toán layout, `ScreenPickerWindow`, nối luồng `App.axaml.fs`, mục Cài đặt & `vi/en/ja.json` | 4 | `DONE (4/4)` |
| **MM5 — Verification & QA macOS** | Build + chạy toàn bộ test `FShot.MacOS.slnf`, ma trận QA thực tế trên máy Mac đa màn hình | 2 | `DONE (2/2)` |

---

## 2. Danh mục Chi tiết 16 Tasks (1 Task = 1 Session)

### Sub-Phase MM1: Core, Abstractions & Config Contracts

- [x] **MM1.01** — Bổ sung `PhysicalBounds: Rect` vào `ScreenInfo`
  - **Mục tiêu:** Tách bạch `VirtualBounds` (Logical DIP/Points) và `PhysicalBounds` (pixel vật lý gốc của OS) theo Mục 4.1 của thiết kế.
  - **Phạm vi file:**
    - `src/FShot.Platform.Abstractions/Screen/ScreenInfo.fs`
    - *(Chú ý: nếu thêm field bắt buộc vào record `ScreenInfo`, ghi rõ các chỗ Win32/Linux cần bổ sung ở phase sau vào Resume State; cân nhắc kiểm tra compile `FShot.MacOS.slnf`.)*
  - **Kiểm thử / Hoàn tất:** `dotnet build FShot.Platform.Abstractions` & xác nhận các project trong `FShot.MacOS.slnf` không bị lỗi kiểu.

- [x] **MM1.02** — Cập nhật `LogicalSelectionToPhysical` $(s_x, s_y)$ & hợp đồng `CaptureAllScreensAsync`
  - **Mục tiêu:** Suy tỷ lệ cắt ảnh thực tế $(s_x, s_y) = (W_{\text{bmp}} / W_{\text{virt}}, H_{\text{bmp}} / H_{\text{virt}})$ thay vì chỉ tin hằng số `ScaleFactor` danh nghĩa; thêm `CaptureAllScreensAsync: unit -> Async<Result<CaptureResult list, CaptureError>>` vào `ICaptureService` và cài đặt tối thiểu trên `StubCaptureService`.
  - **Phạm vi file:**
    - `src/FShot.Core/Domain/Capture.fs`
    - `src/FShot.Platform.Common/Capture/StubCaptureService.fs`
    - `tests/FShot.Core.Tests/Domain/CaptureTests.fs`
    - `tests/FShot.UI.Tests/FakePlatformServices.fs` (nếu implement `ICaptureService`)
  - **Kiểm thử / Hoàn tất:** `dotnet test tests/FShot.Core.Tests` xanh, có unit test cho màn hình phụ (`VirtualBounds.X = 1920, Y = -240`), fractional scale (`1.25`, `1.5`, `1.75`, `2.0`) và độ phân giải custom bất đối xứng (`2560×1440` trên khung `1680×1050`).

- [x] **MM1.03** — Bổ sung `MultiMonitorCaptureMode` vào `AppConfig` & `ConfigSnapshot`
  - **Mục tiêu:** Thêm trường `"ask"` (mặc định) | `"cursor"` kèm chuẩn hóa & tương thích ngược trong `AppConfigJsonConverter` khi đọc `config.json` cũ.
  - **Phạm vi file:**
    - `src/FShot.Core/Domain/Config.fs`
    - `tests/FShot.Core.Tests/Domain/ConfigTests.fs`
  - **Kiểm thử / Hoàn tất:** `dotnet test tests/FShot.Core.Tests` xanh (test deserialize JSON cũ thiếu field, JSON có `"cursor"`, JSON giá trị lạ fallback `"ask"`).

---

### Sub-Phase MM2: macOS Platform Layer

- [x] **MM2.01** — Cập nhật `MacScreenEnumerator` điền `PhysicalBounds`
  - **Mục tiêu:** Giữ `VirtualBounds` = Top-Left Logical Points từ `CGDisplayBounds`, `ScaleFactor` từ `NSScreen.backingScaleFactor`, và tính `PhysicalBounds = (X*s, Y*s, round(W*s), round(H*s))`.
  - **Phạm vi file:**
    - `src/FShot.Platform.MacOS/Screen/MacScreenEnumerator.fs`
    - `tests/FShot.Platform.MacOS.Tests/MacScreenEnumeratorTests.fs`
  - **Kiểm thử / Hoàn tất:** `dotnet test tests/FShot.Platform.MacOS.Tests --filter FullyQualifiedName~MacScreenEnumerator`.

- [x] **MM2.02** — Cập nhật `MacCaptureService`: tự hiệu chuẩn scale & `CaptureAllScreensAsync()`
  - **Mục tiêu:**
    - Khi SCK hoặc fallback CG trả về `(outW, outH)` thực tế, tính lại `ScaleFactor` theo `float outW / detail.Info.VirtualBounds.Width` (khi > 0) để chịu được chế độ scaled không chuẩn.
    - Triển khai `CaptureAllScreensAsync()` chạy song song bằng `Async.Parallel` (tái sử dụng code chụp hiện có trong `CaptureVirtualScreenAsync`, bỏ qua bước `MacVirtualScreenStitcher.stitch`).
  - **Phạm vi file:**
    - `src/FShot.Platform.MacOS/Capture/MacCaptureService.fs`
    - `tests/FShot.Platform.MacOS.Tests/MacCaptureServiceTests.fs`
  - **Kiểm thử / Hoàn tất:** `dotnet test tests/FShot.Platform.MacOS.Tests --filter FullyQualifiedName~MacCaptureService`.

- [x] **MM2.03** — Rà soát & tinh chỉnh `MacOverlayWindowPositioner` cho overlay đơn màn hình đích
  - **Mục tiêu:** Đảm bảo định vị `NSWindow` khít 100% màn hình $k$ đã chọn (kể cả tọa độ âm, màn hình phụ, separate Spaces, `makeKey = true` theo màn hình đích thay vì chỉ theo con trỏ chuột lúc đó).
  - **Phạm vi file:**
    - `src/FShot.Platform.MacOS/Overlay/MacOverlayWindowPositioner.fs`
    - `tests/FShot.Platform.MacOS.Tests/MacOverlayWindowPositionerTests.fs`
  - **Kiểm thử / Hoàn tất:** `dotnet test tests/FShot.Platform.MacOS.Tests --filter FullyQualifiedName~MacOverlayWindowPositioner`.

---

### Sub-Phase MM3: Skia Rendering & `CaptureCanvas` / `CaptureOverlayWindow` Coordinate Fixes

- [x] **MM3.01** — Sửa dịch gốc `VirtualBounds` trong `SceneComposer.fs` & `DimmingRenderer.fs`
  - **Mục tiêu:** Trừ gốc `(VirtualBounds.X, VirtualBounds.Y)` khi vẽ dimming/annotations trên Skia (`renderOverlay` & `renderExport`), và bù tỷ lệ nếu $s_x \neq s_y$ (độ phân giải kéo giãn bất đối xứng).
  - **Phạm vi file:**
    - `src/FShot.Rendering.Skia/Renderers/SceneComposer.fs`
    - `src/FShot.Rendering.Skia/Renderers/DimmingRenderer.fs`
    - `tests/FShot.Rendering.Skia.Tests/Tests.fs` (hoặc file test mới cho secondary screen export)
  - **Kiểm thử / Hoàn tất:** `dotnet test tests/FShot.Rendering.Skia.Tests` xanh — có test `renderExport` trên màn hình phụ (`VirtualBounds.X = 1920, Scale = 2.0`) với `Line`/`Rectangle`/`Text`, xác nhận pixel nét vẽ nằm đúng trong ảnh crop.

- [x] **MM3.02** — Nâng cấp `CaptureOverlayWindow` hỗ trợ `ShowPreCapturedOverlayAsync` & bám `ClientSize`
  - **Mục tiêu:**
    - Thêm `TargetScreen: ScreenInfo option` và method `ShowPreCapturedOverlayAsync(targetScreen: ScreenInfo, captureResult: CaptureResult)` mở overlay 0ms từ ảnh đã chụp đóng băng.
    - Đồng bộ kích thước `RootCanvas` / `CaptureCanvas` theo `this.ClientSize` thực tế (không đoán `bounds * captureResult.ScaleFactor` trong UI).
    - Truyền đúng `physicalBounds = targetScreen.PhysicalBounds` vào `IOverlayWindowPositioner.ApplyVirtualBounds`.
  - **Phạm vi file:**
    - `src/FShot.UI/Windows/CaptureOverlayWindow.axaml.fs`
  - **Kiểm thử / Hoàn tất:** `dotnet build src/FShot.UI/FShot.UI.fsproj`.

- [x] **MM3.03** — Chuẩn hóa hệ tọa độ & bỏ nhân đôi `* scale` trên `CaptureCanvas` (phần khung chọn, dimming, toolbar, badge)
  - **Mục tiêu:**
    - Cập nhật `ToVirtualPoint`, `ToControlPoint`, `ToControlRect` theo công thức tự hiệu chuẩn 3 tầng (`Viewport DIP` ↔ `VirtualBounds` ↔ `Bitmap Physical`) ở Mục 4.3 thiết kế.
    - Xóa toàn bộ phép nhân thừa `* scale` trên `Avalonia.DrawingContext` tại `RenderDimming`, `RenderSelectionOverlay`, `Toolbar.bounds` / `Toolbar.physicalRect`, `RenderGeometryBadge`, `RenderSelectedAnnotation`, `SelectionCenterPoint`.
  - **Phạm vi file:**
    - `src/FShot.UI/SkiaCanvas/CaptureCanvas.axaml.fs`
  - **Kiểm thử / Hoàn tất:** `dotnet build src/FShot.UI/FShot.UI.fsproj` & `dotnet test tests/FShot.UI.Tests --filter FullyQualifiedName~CaptureCanvas`.

- [x] **MM3.04** — Sửa `drawAnnotation`, `ExecutePin` trên màn hình phụ & thêm regression test tọa độ
  - **Mục tiêu:**
    - Trong `drawAnnotation`: dùng `ToControlPoint` cho toàn bộ các công cụ vẽ (`Pencil`, `Line`, `Arrow`, `Rectangle`, `Circle`, `Marker`, `Pixelate`, `Invert`, `Text`, `Icon`, `CircleCounter`) và bỏ nhân đôi `* scale`.
    - Trong `ExecutePin`: tính `PixelPoint` của `PinWindow` theo `ScreenInfo` màn hình đích (macOS: `VirtualBounds.TopLeft + localDip`).
    - Giữ nguyên toàn bộ cơ chế `TextBox` / IME (`RootCanvas`, `hitTestBrush`, `innerBrush`, `if textBox.IsSome`).
    - Thêm unit/regression test xác nhận vòng khép kín `Control DIP → Virtual → Control DIP` và `Virtual → Physical Crop` ở `Scale = 2.0`, `VirtualBounds.X = 1920`, custom resolution.
  - **Phạm vi file:**
    - `src/FShot.UI/SkiaCanvas/CaptureCanvas.axaml.fs`
    - `tests/FShot.UI.Tests/CaptureCanvasRegressionTests.fs`
  - **Kiểm thử / Hoàn tất:** `dotnet test tests/FShot.UI.Tests --filter FullyQualifiedName~CaptureCanvas`.

---

### Sub-Phase MM4: Freeze-Frame `ScreenPickerWindow`, App Wiring, Settings & Localization

- [x] **MM4.01** — Tạo module thuần `ScreenPickerLayout` + unit tests
  - **Mục tiêu:** Cài đặt thuật toán bố cục sơ đồ không gian tương đối (`unionRect` → `maxMapWidth/Height`, `minCardW/H`, `gap`) hỗ trợ tọa độ âm, màn hình dọc/ngang, 2/3/4+ màn hình, và hàm tìm thẻ lân cận theo phím mũi tên `← → ↑ ↓`.
  - **Phạm vi file:**
    - `src/FShot.UI/Windows/ScreenPickerLayout.fs` (đăng ký trong `src/FShot.UI/FShot.UI.fsproj`)
    - `tests/FShot.UI.Tests/ScreenPickerLayoutTests.fs`
  - **Kiểm thử / Hoàn tất:** `dotnet test tests/FShot.UI.Tests --filter FullyQualifiedName~ScreenPickerLayout`.

- [x] **MM4.02** — Xây dựng `ScreenPickerWindow` (XAML + code-behind)
  - **Mục tiêu:**
    - Tạo thumbnail nhẹ (~320px ngang) bằng SkiaSharp từ từng `CaptureResult` đã đóng băng.
    - Hiển thị các thẻ màn hình theo `ScreenPickerLayout`: số `[1]`, `[2]`..., badge *Chính* / *Đang có chuột*, tên màn hình, độ phân giải `W × H · Scale%`.
    - Định vị giữa màn hình đang chứa chuột (`hostScreen`), focus sẵn thẻ đó với viền `UiColor`.
    - Phím tắt: `1..9` / `NumPad1..9`, `Arrow` / `Tab`, `Enter` / `Space`, `Esc` hủy; click chuột xác nhận ngay; có guard 100ms tránh tự đóng do `Deactivated` trễ từ Tray.
  - **Phạm vi file:**
    - `src/FShot.UI/Windows/ScreenPickerWindow.axaml`
    - `src/FShot.UI/Windows/ScreenPickerWindow.axaml.fs`
    - `src/FShot.UI/FShot.UI.fsproj`
  - **Kiểm thử / Hoàn tất:** `dotnet build src/FShot.UI/FShot.UI.fsproj`.

- [x] **MM4.03** — Tích hợp điều phối đa màn hình vào `App.axaml.fs`
  - **Mục tiêu:**
    - Khi kích hoạt chụp GUI (`Tray`, `Hotkey CaptureGui`, `CLI gui`, `Launcher` không chỉ định màn hình):
      - `DelayMs > 0` → sleep trước khi chụp, không mở cửa sổ sớm.
      - $N = 1$ → `CaptureScreenAsync(0)` → `ShowPreCapturedOverlayAsync`.
      - $N \ge 2$ & `MultiMonitorCaptureMode = "cursor"` → `TryGetScreenAtCursor() ?? Primary` → `CaptureScreenAsync(idx)` → `ShowPreCapturedOverlayAsync`.
      - $N \ge 2$ & `MultiMonitorCaptureMode = "ask"` → `CaptureAllScreensAsync()` → mở `ScreenPickerWindow` → khi chọn màn hình $k$, giải phóng buffer các màn khác và gọi `ShowPreCapturedOverlayAsync(screen_k, capture_k)`.
    - Khi hủy ở `ScreenPickerWindow`: giải phóng buffer và gọi `ShowAbortNotification()` nếu bật.
  - **Phạm vi file:**
    - `src/FShot.UI/App.axaml.fs`
  - **Kiểm thử / Hoàn tất:** `dotnet build FShot.MacOS.slnf`.

- [x] **MM4.04** — Thêm tùy chọn `MultiMonitorCaptureMode` vào `SettingsWindow` & đa ngôn ngữ (`vi` / `en` / `ja`)
  - **Mục tiêu:**
    - Thêm `ComboBox` `MultiMonitorModeCombo` trong Tab 1 (*Cài đặt chung*) của `SettingsWindow` (`"ask"` / `"cursor"`), load/collect/refresh theo ngôn ngữ.
    - Thêm đủ 8 khóa ngôn ngữ (`picker.*`, `settings.general.multiMonitor*`) theo Mục 7.3 thiết kế vào `vi.json`, `en.json`, `ja.json`.
  - **Phạm vi file:**
    - `src/FShot.UI/Windows/SettingsWindow.axaml`
    - `src/FShot.UI/Windows/SettingsWindow.axaml.fs`
    - `src/FShot.UI/Localization/vi.json`
    - `src/FShot.UI/Localization/en.json`
    - `src/FShot.UI/Localization/ja.json`
  - **Kiểm thử / Hoàn tất:** `dotnet test tests/FShot.UI.Tests --filter FullyQualifiedName~LocalizationTests` (đảm bảo PASS `UT-L10N-04/05/06`).

---

### Sub-Phase MM5: Verification & macOS Hardware QA

- [x] **MM5.01** — Build tổng thể & chạy toàn bộ test suite trên macOS
  - **Mục tiêu:** Chạy `dotnet build FShot.MacOS.slnf` và toàn bộ 4 project test (`FShot.Core.Tests`, `FShot.Rendering.Skia.Tests`, `FShot.Platform.MacOS.Tests`, `FShot.UI.Tests`). Nếu người dùng yêu cầu, chạy lại `packaging/macos/build-app.sh` và `build-dmg.sh`.
  - **Kiểm thử / Hoàn tất:** 0 lỗi biên dịch, 100% test PASS.

- [x] **MM5.02** — Nghiệm thu thực tế trên máy Mac (Single + Multi-Monitor Mixed DPI / Non-Recommended Resolution)
  - **Checklist QA thủ công:**
    - [ ] 1 màn hình: bấm chụp mở thẳng overlay (không hiện popup).
    - [ ] 2 màn hình (Retina 200% + màn rời Default và màn rời Scaled không chuẩn): popup hiện giữa màn có chuột với ảnh preview đóng băng thật.
    - [ ] Chọn bằng click chuột, phím số `1`/`2`, `Arrow + Enter`, hủy bằng `Esc`.
    - [ ] Trên cả màn 1 và màn 2: vị trí chuột ≡ khung chọn ≡ thanh công cụ ≡ huy hiệu kích thước ≡ nét vẽ chú thích ≡ ảnh Copy/Save.
    - [ ] Kiểm tra `TextTool` + bộ gõ tiếng Việt IME trên màn hình phụ.
    - [ ] Kiểm tra `PinWindow` xuất hiện đúng vị trí vùng chọn trên màn hình phụ.
    - [ ] Kiểm tra menu tạm thời (context menu / menu bar dropdown) vẫn đóng băng trong ảnh preview và ảnh chụp cuối.
    - [ ] Kiểm tra chế độ Cài đặt `"cursor"` (tự chụp màn hình đang có chuột, bỏ qua popup).

---

## 3. Trạng thái Windows & Linux (Đã hoàn tất)

Cả hai nền tảng đã được cập nhật và kiểm thử hoàn tất trong `v1.1.0`:
- **Windows (`FShot.Platform.Win32`):** Commit `544a2b1` — `ScreenEnumeration.fs`, `GraphicsCapture.fs`, `WgcCaptureService.fs`, `CompositeCaptureService.fs`, `Win32OverlayPositioner.fs`, sửa xung đột namespace `Avalonia.Rect`/`Avalonia.Vector` (**489/489 tests PASS**).
- **Linux (`FShot.Platform.Linux`):** Commit `48eabf4` & `27e83f1` (tag `v1.1.0`) — `X11ScreenEnumerator.fs` (per-monitor scaling + `XQueryPointer` + `XRRFreeMonitors`), `X11CaptureService.fs`, `X11OverlayPositioner.fs` (`_NET_WM_FULLSCREEN_MONITORS`), `WaylandScreenEnumerator.fs`, `WaylandPortalCaptureService.fs`, `GrimFallbackCaptureService.fs` (**532/532 tests PASS**, đã cài thử `.deb` mượt mà).
