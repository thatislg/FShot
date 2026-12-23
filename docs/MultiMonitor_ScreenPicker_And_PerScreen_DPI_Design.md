# Thiết kế Tổng quan Đa Nền Tảng: Bộ Chọn Màn Hình Đóng Băng (Freeze-Frame Screen Picker) & Chuẩn Hóa Hệ Tọa Độ Đa DPI (Windows · macOS · Linux)

- **Mã tài liệu:** `MultiMonitor_ScreenPicker_And_PerScreen_DPI_Design.md`
- **Vị trí:** `docs/MultiMonitor_ScreenPicker_And_PerScreen_DPI_Design.md`
- **Hệ điều hành áp dụng:** Windows (`Win32 PerMonitorV2`), macOS (`Quartz / AppKit`), Linux (`X11 RandR` & `Wayland Portal / XWayland`)
- **Tài liệu liên quan & cập nhật:**
  - [FreezeFrame_Capture_And_TextOverlay_Design.md](file:///Users/lmo1720/Self-App/FShot/docs/FreezeFrame_Capture_And_TextOverlay_Design.md)
  - [01_07_DpiAndScaling.md](file:///Users/lmo1720/Self-App/FShot/docs/2.Design/Phase1/01_Geometry/01_07_DpiAndScaling.md)
  - [01_02_CoreContracts.md](file:///Users/lmo1720/Self-App/FShot/docs/2.Design/Phase2/01_Platform_Abstractions/01_02_CoreContracts.md)
  - [01_04_OverlayHostStrategy.md](file:///Users/lmo1720/Self-App/FShot/docs/2.Design/Phase2/01_Platform_Abstractions/01_04_OverlayHostStrategy.md)
  - [02_03_OverlaySpacesAndNotch.md](file:///Users/lmo1720/Self-App/FShot/docs/2.Design/Phase3/02_MacOS_Capture_And_Overlay/02_03_OverlaySpacesAndNotch.md)
  - [06_03_WaylandOverlayAndShortcuts.md](file:///Users/lmo1720/Self-App/FShot/docs/2.Design/Phase2/06_Platform_Linux_Wayland/06_03_WaylandOverlayAndShortcuts.md)

---

## 1. Bối cảnh & Mô tả Vấn đề (Problem Statement)

### 1.1. Hiện tượng lỗi thực tế

- Khi máy chỉ có **1 màn hình ở độ phân giải chuẩn (100% scale / 1:1)**, việc quét chuột chọn vùng chụp và xuất ảnh hoạt động bình thường.
- Tuy nhiên, khi người dùng sử dụng **từ 2 màn hình trở lên**, trong đó mỗi màn hình có **độ phân giải khác nhau**, **tỷ lệ phóng đại (DPI / Scale) khác nhau**, hoặc sử dụng **độ phân giải tùy chỉnh không phải Recommended** (ví dụ: MacBook Retina 200% ghép với màn rời đặt độ phân giải scaled HiDPI/Low-Res; Windows màn 4K 150% ghép với màn 1080p 100%/125%; Linux đa màn hình fractional scaling), xuất hiện lỗi nghiêm trọng:
  1. **Chuột một nơi, khung vùng chọn / thanh công cụ / nét vẽ một nơi** (bị nhân lệch tọa độ hoặc trôi sang vị trí khác).
  2. **Ảnh xuất ra (Copy / Save / Pin) bị cắt sai vùng** so với vùng người dùng nhìn thấy trong khung chọn, hoặc mất nét vẽ chú thích trên màn hình phụ.
  3. Trên macOS (*Displays have separate Spaces*) và Linux Wayland, một cửa sổ overlay duy nhất không thể phủ chuẩn qua nhiều màn hình có DPI khác nhau.

### 1.2. Mục tiêu thiết kế

1. **Giải pháp UX kiểu Đa Màn Hình Trực Quan (lấy cảm hứng từ Flameshot nhưng giữ đặc tính Freeze-Frame 0ms):**
   - Khi chỉ có **1 màn hình**: Chụp và mở overlay ngay lập tức trên màn hình đó (không hỏi thêm bước nào).
   - Khi có **≥ 2 màn hình**:
     - **Mặc định (`"ask"`):** Ngay khoảnh khắc bấm chụp, hệ thống **chụp đóng băng đồng thời tất cả các màn hình** vào RAM, sau đó hiển thị **Popup Chọn Màn Hình (`ScreenPickerWindow`)** ngay tại trung tâm màn hình đang có con trỏ chuột. Popup hiển thị sơ đồ bố cục kèm **ảnh preview thu nhỏ thực tế** của từng màn hình, phím tắt `1, 2, 3...` và thông số độ phân giải. Khi người dùng chọn màn hình nào, mở ngay `CaptureOverlayWindow` **chỉ trên đúng màn hình đó** trong **0ms** với bức ảnh đã đóng băng sẵn.
     - **Tùy chọn trong Cài đặt (`"cursor"`):** Cho phép người dùng muốn thao tác nhanh bật chế độ *"Tự động chụp màn hình đang chứa con trỏ chuột"* để bỏ qua popup.
2. **Chuẩn hóa tuyệt đối Toán học Tọa độ & Scale trên cả 3 OS (Windows, macOS, Linux X11 & Wayland):**
   - Mỗi phiên chụp tương tác chỉ gắn với **1 màn hình đích duy nhất**, tại đúng tọa độ, kích thước logical DIP, kích thước physical pixel và hệ số scale thực tế của riêng màn hình đó.
   - Đảm bảo khớp **1:1 từng pixel** giữa: **Vị trí con trỏ chuột** $\equiv$ **Khung chọn & Nét vẽ trên `CaptureCanvas`** $\equiv$ **Vùng ảnh cắt ra trong `SceneComposer.renderExport`**, kể cả ở các độ phân giải không chuẩn (non-recommended / custom scaled / stretched aspect ratio).

---

## 2. Chẩn đoán 5 Nguyên nhân Gốc rễ trong Kiến trúc & Mã nguồn Hiện tại

Qua kiểm tra toàn bộ các tầng `FShot.UI`, `FShot.Rendering.Skia`, `FShot.Platform.Win32`, `FShot.Platform.MacOS` và `FShot.Platform.Linux`, hiện tượng lệch tọa độ đến từ **5 lỗi kiến trúc cộng hưởng** trên cả 3 hệ điều hành:

### 2.1. Nguyên nhân 1 (Cả 3 OS — `CaptureCanvas.axaml.fs`): Nhân đôi `ScaleFactor` trên `Avalonia.DrawingContext` & Thiếu dịch gốc `ToControlPoint`

Trong Avalonia, `CaptureCanvas.Bounds` (`0 .. LogicalW`, `0 .. LogicalH`), tọa độ chuột `e.GetPosition(this)`, và toàn bộ lệnh vẽ trên `Avalonia.Media.DrawingContext` **đều đã nằm sẵn trong không gian Logical DIP** (tầng compositor của Avalonia tự động nhân với `TopLevel.RenderScaling`).

Tuy nhiên trong `src/FShot.UI/SkiaCanvas/CaptureCanvas.axaml.fs`:
- Ảnh nền được vẽ phủ khớp `this.Bounds` (Logical DIP):
  `context.DrawImage(bitmap, Rect(0, 0, result.Width, result.Height), this.Bounds)`
- Chuột `ToVirtualPoint(e)` đọc `e.GetPosition(this)` (Logical DIP) + `VirtualBounds.X/Y`.
- **Thế nhưng** khi vẽ giao diện đè lên ảnh nền, hàng loạt hàm lại **nhân thêm `scale = result.ScaleFactor.Value` một lần nữa**:
  - `RenderDimming` (dòng 2019): `localBounds.X * scale`, `localBounds.Width * scale`...
  - `RenderSelectionOverlay` (dòng 2064): `localBounds.X * scale`, `localCenter.X * scale`...
  - `Toolbar.bounds` / `Toolbar.physicalRect` (dòng 86): nhân `localBounds * scale`, trong khi sự kiện click chuột `OnPointerPressed` lại kiểm tra va chạm với `avPoint` (chưa nhân `scale`)!
  - `RenderGeometryBadge` (dòng 2146), `RenderSelectedAnnotation` (dòng 2184), `SelectionCenterPoint` (dòng 1030): đều nhân `* scale`.
  - `drawAnnotation` (dòng 2224): `let avPoint (p: Point) = Avalonia.Point(p.X * scale, p.Y * scale)` — **vừa nhân thừa `scale`, vừa quên gọi `ToControlPoint` để trừ `VirtualBounds.X/Y`**!

> **Hệ quả số học:** Trên màn hình có `ScaleFactor = 2.0` (macOS Retina / chế độ HiDPI scaled) hoặc `1.5` (Windows 150%), khi chuột nhấn kéo tại tọa độ `x = 400 DIP`, khung chọn trên màn hình bị vẽ văng sang `x = 400 × 2.0 = 800 DIP`! Trên màn hình phụ số 2 (`VirtualBounds.X = 1920`), mọi nét vẽ chú thích bị vẽ ở `(1920 + 400) × scale` — bay hoàn toàn khỏi màn hình!

### 2.2. Nguyên nhân 2 (Cả 3 OS — `SceneComposer.fs` & `DimmingRenderer.fs`): Lệch gốc `VirtualBounds.X/Y` khi xuất ảnh trên Màn hình phụ

Trong `src/FShot.Rendering.Skia/Renderers/SceneComposer.fs` (`renderExport`, dòng 113–122):
- `physicalSelection = captureResult.LogicalSelectionToPhysical selection.Bounds` đã trừ gốc màn hình: `left = (selection.Left - VirtualBounds.X) * s`.
- Sau đó `canvas.Translate(-physicalSelection.X, -physicalSelection.Y)` chỉ dịch theo `physicalSelection`, nhưng `AnnotationRenderer.renderAnnotation` lại vẽ điểm `p` tại `p.X * s` (**chưa trừ `VirtualBounds.X * s`**).
- Hệ quả: Trên bất kỳ màn hình phụ nào có `VirtualBounds.X != 0` hoặc `VirtualBounds.Y != 0`, toàn bộ mũi tên, chữ, khung vẽ bị dịch lệch đi `(VirtualBounds.X * s, VirtualBounds.Y * s)` pixel và biến mất khỏi ảnh xuất ra!

### 2.3. Nguyên nhân 3 (Windows & Linux X11): Lẫn lộn Physical Pixel và Logical DIP trong `ScreenInfo`

Hợp đồng gốc của `ScreenInfo.VirtualBounds` quy định đơn vị là **Logical DIP**, để `PhysicalSize = VirtualBounds × ScaleFactor`. Tuy nhiên:
- **Trên Windows (`PerMonitorV2` trong `app.manifest`):**
  - Win32 `GetMonitorInfo` trả `rcMonitor` theo **Physical Pixels** (ví dụ màn 4K 150% trả `3840 × 2160`, màn 2 bên phải trả `Left = 3840`).
  - `ScreenEnumeration.fs` hiện gán thẳng `rcMonitor` (Physical) vào `VirtualBounds` (Logical)!
  - Kéo theo `WgcCaptureService`, `WindowsCaptureService` (GDI BitBlt) và `Win32OverlayPositioner` lấy `VirtualBounds * ScaleFactor` → nhân tiếp với `1.5` thành `5760 × 3240`, đọc lệch tọa độ `BitBlt` của màn hình 2 sang `3840 × 1.5 = 5760`, và đặt kích thước cửa sổ Avalonia sai gấp `scale` lần!
- **Trên Linux X11:**
  - `XRRGetMonitors` trả tọa độ Physical Pixel trên Root Window, nhưng `X11ScreenEnumerator` chỉ suy đoán **1 hệ số `scale` chung duy nhất** cho toàn bộ màn hình (sai khi 2 màn hình khác DPI), còn `TryGetScreenAtCursor()` đang để `TODO` luôn trả về màn hình Primary.

### 2.4. Nguyên nhân 4 (Cả 3 OS — Độ phân giải không chuẩn / Non-Recommended Resolution): Giả định cứng `BitmapSize == VirtualBounds × ScaleFactor`

Khi người dùng chọn độ phân giải không phải *Recommended* (ví dụ màn vật lý `2560×1440` nhưng ép xuất chế độ scaled `2048×1152`, `1680×1050`, hoặc tỷ lệ khung hình bị kéo giãn `16:10` trên màn `16:9`):
- Kích thước buffer ảnh thực tế trả về từ OS (`CaptureResult.Width × Height`, ví dụ từ `CGDisplayCreateImage`, `Wayland Portal`, hoặc custom mode) có thể có tỷ lệ `Width / VirtualBounds.Width` khác với `ScaleFactor` danh nghĩa mà OS báo cáo, hoặc tỷ lệ trục X khác nhẹ tỷ lệ trục Y.
- Ngoài ra, nếu `TopLevel.RenderScaling` thực tế của cửa sổ Avalonia lệch nhẹ so với `ScreenInfo.ScaleFactor`, việc gán cứng `CaptureCanvas.Width <- bounds.Width` (thay vì bám theo `Window.ClientSize` thực tế) làm khung hiển thị ảnh nền và hệ tọa độ chuột lệch nhau.

### 2.5. Nguyên nhân 5 (Cả 3 OS — `App.axaml.fs`): Mở 1 cửa sổ Overlay đơn lẻ trải dài qua nhiều màn hình Mixed-DPI

Hiện tại `App.axaml.fs` khi chụp GUI luôn gọi `showCaptureOverlay desktop request None` → gọi `CaptureVirtualScreenAsync()` ghép tất cả màn hình vào 1 ảnh chung rồi mở **1 cửa sổ `CaptureOverlayWindow` duy nhất**:
- **Windows:** Một `HWND` trải qua 2 màn hình có DPI `100%` và `150%` chỉ có duy nhất **1 giá trị `RenderScaling`** tại một thời điểm (theo màn hình chiếm diện tích lớn hơn), khiến hệ tọa độ chuột của Avalonia bị bóp méo trên màn hình còn lại.
- **macOS:** Chế độ mặc định *Displays have separate Spaces* của WindowServer **cắt cụt** mọi cửa sổ trải qua ranh giới 2 màn hình, đồng thời `MacVirtualScreenStitcher` ép mọi màn hình về `maxScale`.
- **Linux Wayland:** Giao thức `xdg-shell` **cấm hoàn toàn** một cửa sổ ứng dụng tự đặt tọa độ phủ qua nhiều `wl_output`.

---

## 3. Kiến trúc Tổng quan Giải pháp Đa Nền Tảng (Unified Cross-OS Architecture)

### 3.1. Tư tưởng cốt lõi: "Chụp Đóng Băng Đồng Loạt — Chọn 1 Màn Hình — Overlay Độc Lập Chuẩn Theo Màn Hình Đó"

Thay vì ép 1 cửa sổ phủ qua nhiều màn hình khác độ phân giải/DPI (Mô hình 1 cũ) hoặc mở đồng loạt $N$ cửa sổ fullscreen dễ xung đột focus/Wayland output (Mô hình 2 cũ), F-Shot thống nhất **một kiến trúc duy nhất trên cả Windows, macOS và Linux**:

```mermaid
flowchart TD
    Trigger["Kích hoạt chụp GUI\n(Click Tray / Hotkey CaptureGui / CLI gui / D-Bus / Launcher)"]
    Delay{"DelayMs > 0?"}
    Sleep["Async.Sleep(DelayMs)\n(Không hiện cửa sổ, không cướp Focus)"]
    Enum["IScreenEnumerator.GetScreens()"]
    Count{"Số màn hình N?"}

    SingleCap["ICaptureService.CaptureScreenAsync(0)\n(Chụp đúng độ phân giải gốc Màn 0)"]
    ModeCheck{"Config.MultiMonitorCaptureMode?"}

    CursorResolve["TryGetScreenAtCursor() ?? Primary"]
    CursorCap["ICaptureService.CaptureScreenAsync(cursorScreen.Index)"]

    FreezeAll["ICaptureService.CaptureAllScreensAsync()\n(Đóng băng đồng thời cả N màn hình vào RAM\ngiữ nguyên menu tạm thời & độ phân giải gốc từng màn)"]
    ShowPicker["Mở ScreenPickerWindow tại tâm màn hình đang có chuột\n(Hiển thị sơ đồ vị trí + Thumbnail thực tế + [1] [2] [3] + W×H @ Scale%)"]
    UserPick{"Người dùng chọn?"}
    CancelPick["Esc / Hủy:\nGiải phóng cả N buffers\nBắn AbortNotification (nếu bật)"]
    SelectScreen["Chọn Màn hình k\n(Click chuột / Phím 1..9 / Arrow + Enter)"]
    FreeOthers["Giải phóng ngay RAM các buffer j ≠ k"]

    OpenOverlay["Mở 1 CaptureOverlayWindow DUY NHẤT trên Màn hình k\n- Nhận trực tiếp (ScreenInfo_k, CaptureResult_k) -> 0ms delay\n- Định vị khớp 100% biên giới Màn hình k\n- RenderScaling & Tọa độ khớp tuyệt đối 1:1 với Màn hình k"]

    Trigger --> Delay
    Delay -- Có --> Sleep --> Enum
    Delay -- Không --> Enum
    Enum --> Count
    Count -- "N = 1" --> SingleCap --> OpenOverlay
    Count -- "N ≥ 2" --> ModeCheck
    ModeCheck -- "'cursor' (Tự chụp màn có chuột)" --> CursorResolve --> CursorCap --> OpenOverlay
    ModeCheck -- "'ask' (Mặc định: Hỏi chọn màn hình)" --> FreezeAll --> ShowPicker --> UserPick
    UserPick -- "Hủy (Esc)" --> CancelPick
    UserPick -- "Chọn màn hình k" --> SelectScreen --> FreeOthers --> OpenOverlay
```

### 3.2. Trình tự thời gian (Sequence Diagram) đảm bảo Freeze-Frame 0ms

```mermaid
sequenceDiagram
    autonumber
    actor User as Người dùng
    participant OS as OS WindowServer / Compositor
    participant App as App / CaptureSessionCoordinator
    participant Cap as ICaptureService (Win32 / macOS / Linux)
    participant Picker as ScreenPickerWindow
    participant Overlay as CaptureOverlayWindow (Màn hình k)

    User->>App: Bấm PrintScreen / Click Tray (khi đang mở menu tạm thời trên Màn hình 2)
    Note over App,OS: GIAI ĐOẠN 1: CHỤP ĐÓNG BĂNG NGẦM (Zero Focus Theft)
    App->>Cap: CaptureAllScreensAsync() (trước khi mở bất kỳ cửa sổ nào)
    Cap-->>App: Trả về [(Screen 0, Capture 0), (Screen 1, Capture 1), ...] ở native resolution riêng từng màn

    Note over App,Picker: GIAI ĐOẠN 2: HIỆN POPUP CHỌN MÀN HÌNH TẠI MÀN ĐANG CÓ CHUỘT
    App->>Picker: Tạo thumbnail nhẹ từ Capture 0..N-1 & Show() ở tâm màn hình chứa chuột
    Picker-->>User: Hiển thị sơ đồ 2+ màn hình nhỏ kèm ảnh preview đã đóng băng (dính cả menu tạm!)
    User->>Picker: Click vào Màn hình 2 (hoặc nhấn phím '2' / Enter)

    Note over Picker,Overlay: GIAI ĐOẠN 3: CHUYỂN TIẾP TỨC THÌ 0MS SANG OVERLAY MÀN HÌNH 2
    Picker->>App: Trả về kết quả Selected(Screen 1, Capture 1)
    App->>Picker: Close() + Giải phóng mảng Pixels của Capture 0
    App->>Overlay: ShowPreCapturedOverlayAsync(Screen 1, Capture 1)
    Overlay->>OS: ApplyScreenBounds(Screen 1) -> Phủ khít 100% Màn hình 2 ở đúng DPI của Màn hình 2
    Overlay-->>User: Hiển thị ảnh đóng băng sắc nét 1:1, chuột & vùng chọn khớp tuyệt đối từng pixel!
```

> [!IMPORTANT]
> **Tại sao chụp đóng băng tất cả màn hình TRƯỚC KHI hiện `ScreenPickerWindow` là tối ưu nhất?**
> 1. **Không mất menu tạm thời (Context Menu / Tooltip / Taskbar Flyout):** Khi `ScreenPickerWindow` xuất hiện để nhận phím `1, 2, Esc`, OS sẽ đóng các popup tạm trên màn hình thật, nhưng nội dung của chúng trên mọi màn hình đã được đóng băng an toàn trong RAM.
> 2. **Không bao giờ chụp dính bóng của `ScreenPickerWindow`:** Vì không cần chụp lại sau khi đóng `ScreenPickerWindow`, loại bỏ hoàn toàn rủi ro hiệu ứng fade-out của Window Manager trên macOS / GNOME / KDE / Windows DWM còn lưu bóng mờ trong ảnh chụp.
> 3. **Tốc độ mở Overlay 0ms & tối ưu trên Linux Wayland:** Trên Wayland, `xdg-desktop-portal` chỉ được gọi **đúng 1 lần duy nhất** để lấy ảnh toàn hệ thống rồi cắt thành $N$ màn hình, người dùng không bao giờ bị hộp thoại Portal hỏi lặp lại.

---

## 4. Chuẩn hóa Hợp đồng Tọa độ & Mô hình Toán học Đa DPI / Độ Phân Giải Không Chuẩn

### 4.1. Tách bạch `VirtualBounds` (Logical DIP) và `PhysicalBounds` (Native Framebuffer) trong `ScreenInfo`

Trên môi trường Mixed-DPI của Windows và Linux X11, tọa độ gốc vật lý của màn hình thứ 2 (`rcMonitor.Left = 3840`) phụ thuộc vào kích thước vật lý của màn hình thứ 1, không thể tính ngược bằng cách lấy `LogicalX * ScaleFactor_2`. Do đó, `ScreenInfo` trong `FShot.Platform.Abstractions.Screen` cần lưu tường minh **cả hai hệ quy chiếu**:

```fsharp
type ScreenInfo =
    {
      Index: int
      Name: string
      IsPrimary: bool
      /// Hệ tọa độ Logical (DIP / Points):
      /// - Width, Height: kích thước Logical DIP của màn hình (khớp Avalonia Window ClientSize).
      /// - X, Y: tọa độ Logical dùng cho bố cục tương đối giữa các màn hình & không gian domain.
      VirtualBounds: Rect
      /// Hệ tọa độ Physical / Native của OS:
      /// - Win32: chính xác rcMonitor từ GetMonitorInfo (physical pixels).
      /// - Linux X11: chính xác XRRMonitorInfo (root window pixels).
      /// - Linux Wayland: Avalonia Screen.Bounds (compositor pixels).
      /// - macOS: kích thước pixel vật lý (round(W * scale), round(H * scale)) của framebuffer.
      PhysicalBounds: Rect
      /// Hệ số phóng đại DPI / BackingScaleFactor của riêng màn hình này (1.0, 1.25, 1.5, 2.0...).
      ScaleFactor: ScaleFactor
    }
```

### 4.2. Bảng Quy Chiếu Tọa Độ Chuẩn Giữa 3 Hệ Điều Hành (4 Môi trường Hiển thị)

| Thành phần | Windows (`PerMonitorV2`) | macOS (`CoreGraphics + AppKit`) | Linux X11 (`XRandR + X11`) | Linux Wayland (`Portal + Avalonia`) |
| :--- | :--- | :--- | :--- | :--- |
| **Nguồn đọc màn hình** | `EnumDisplayMonitors` + `GetMonitorInfo` + `GetDpiForMonitor` | `CGGetActiveDisplayList` + `CGDisplayBounds` + `NSScreen.backingScaleFactor` | `XRRGetMonitors` kết hợp `Avalonia.Window.Screens` (per-monitor scaling) | `Avalonia.Window.Screens` (`Screen.Bounds` & `Screen.Scaling`) |
| **`ScaleFactor` ($s_k$)** | `dpiX / 96.0` (per-HMONITOR) | `NSScreen.backingScaleFactor` (`1.0` hoặc `2.0`) | `AvaloniaScreen.Scaling` (fallback `GDK_SCALE` / `Xft.dpi / 96`) | `AvaloniaScreen.Scaling` (`1.0`, `1.25`, `1.5`, `2.0`...) |
| **`PhysicalBounds`** | `(rc.Left, rc.Top, rc.W, rc.H)` *(physical px)* | `(bounds.X * s, bounds.Y * s, round(bounds.W * s), round(bounds.H * s))` | `(xrr.X, xrr.Y, xrr.Width, xrr.Height)` *(root px)* | `(avBounds.X, avBounds.Y, avBounds.W, avBounds.H)` *(px)* |
| **`VirtualBounds` (Logical)** | `(rc.Left / s, rc.Top / s, rc.W / s, rc.H / s)` *(DIP)* | `(cgBounds.X, cgBounds.Y, cgBounds.W, cgBounds.H)` *(Points)* | `(xrr.X / s, xrr.Y / s, xrr.W / s, xrr.H / s)` *(DIP)* | `(avBounds.X / s, avBounds.Y / s, avBounds.W / s, avBounds.H / s)` *(DIP)* |
| **Tọa độ con trỏ (`TryGetScreenAtCursor`)** | `GetCursorPos` *(physical px)* $\rightarrow$ so khớp `PhysicalBounds` | `CGEventGetLocation` *(logical top-left pt)* $\rightarrow$ so khớp `VirtualBounds` | `XQueryPointer` *(root px)* $\rightarrow$ so khớp `PhysicalBounds` | `XQueryPointer` qua XWayland (hoặc fallback Primary) |
| **Định vị `CaptureOverlayWindow`** | `SetWindowPos` dùng **`PhysicalBounds`** (tránh nhân đôi `scale`!) | `NSWindow.setFrame` dùng **`VirtualBounds`** đổi sang Bottom-Left qua `PrimaryHeight` | `XMoveResizeWindow` dùng **`PhysicalBounds`** + EWMH `_NET_WM_STATE_ABOVE` | `Position = PhysicalBounds.TopLeft` + EWMH `_NET_WM_FULLSCREEN_MONITORS = k` + `FullScreen` |
| **Định vị `PinWindow` (`Avalonia.PixelPoint`)** | `PhysicalBounds.TopLeft + localDip * s` | `VirtualBounds.TopLeft + localDip` | `PhysicalBounds.TopLeft + localDip * s` | `PhysicalBounds.TopLeft + localDip * s` |

---

### 4.3. Mô hình Toán học Bất biến 3 Tầng (Triệt tiêu 100% lệch tọa độ ở mọi Độ phân giải Không chuẩn)

Khi `CaptureOverlayWindow` mở độc lập trên một màn hình $k$, có 3 không gian tọa độ tham gia:

1. **Không gian Viewport Avalonia (`Control-Local DIP`)**:
   - Kích thước thực tế của `CaptureCanvas` sau khi cửa sổ đã định vị lên màn hình $k$:
     $$W_{\text{view}} = \text{CaptureCanvas.Bounds.Width}, \quad H_{\text{view}} = \text{CaptureCanvas.Bounds.Height}$$
   - Tọa độ chuột `avPoint = e.GetPosition(this)` luôn nằm trong $[0, W_{\text{view}}] \times [0, H_{\text{view}}]$.
   - Ảnh nền đóng băng được vẽ phủ khít toàn bộ khung này:
     $$\text{DrawImage}\big(\text{bitmap}, \text{src} = (0, 0, W_{\text{bmp}}, H_{\text{bmp}}), \text{dst} = (0, 0, W_{\text{view}}, H_{\text{view}})\big)$$

2. **Không gian Domain (`VirtualBounds` Logical Space)**:
   - Gốc $(X_0, Y_0) = (\text{CaptureResult.VirtualBounds.X}, \text{CaptureResult.VirtualBounds.Y})$, kích thước $(W_{\text{virt}}, H_{\text{virt}}) = (\text{CaptureResult.VirtualBounds.Width}, \text{CaptureResult.VirtualBounds.Height})$.
   - Mọi dữ liệu trong `OverlayState` (`Selection.Bounds`, `Annotation` points, `HitTesting`) được lưu trong không gian này.

3. **Không gian Bitmap Vật lý (`Physical Bitmap Pixel Space`)**:
   - Kích thước thực của mảng byte `CaptureResult.Pixels`: $(W_{\text{bmp}}, H_{\text{bmp}}) = (\text{CaptureResult.Width}, \text{CaptureResult.Height})$.

#### Công thức chuyển đổi tự hiệu chuẩn (Self-Calibrating Bijection)

Đặt tọa độ chuẩn hóa $(u, v) \in [0, 1] \times [0, 1]$ trên bề mặt màn hình $k$:

- **Chiều 1 — Từ Chuột (`Control-Local DIP`) sang `Domain Space` (`ToVirtualPoint`):**
  $$x_{\text{virt}} = X_0 + x_{\text{ctrl}} \times \frac{W_{\text{virt}}}{W_{\text{view}}}, \qquad y_{\text{virt}} = Y_0 + y_{\text{ctrl}} \times \frac{H_{\text{virt}}}{H_{\text{view}}}$$

- **Chiều 2 — Từ `Domain Space` ngược về `Avalonia DrawingContext` (`ToControlPoint` / `ToControlRect`):**
  $$x_{\text{ctrl}} = (x_{\text{virt}} - X_0) \times \frac{W_{\text{view}}}{W_{\text{virt}}}, \qquad y_{\text{ctrl}} = (y_{\text{virt}} - Y_0) \times \frac{H_{\text{view}}}{H_{\text{virt}}}$$
  > **QUY TẮC BẮT BUỘC TRÊN `CaptureCanvas.Render`:**
  > Toàn bộ `RenderDimming`, `RenderSelectionOverlay`, `Toolbar.bounds`, `RenderGeometryBadge`, `RenderSelectedAnnotation`, `SelectionCenterPoint`, `ShowTextInput` và **`drawAnnotation`** đều vẽ trực tiếp bằng tọa độ `ToControlPoint` / `ToControlRect` (**KHÔNG nhân thêm `result.ScaleFactor.Value`**!). Độ dày nét vẽ (`StrokeWidth`), cỡ chữ (`FontSize`), bán kính pin/counter trên `DrawingContext` cũng giữ nguyên đơn vị DIP để Avalonia tự nhân `RenderScaling` sắc nét.

- **Chiều 3 — Từ `Domain Space` sang `Physical Bitmap Pixel` khi Crop & Export (`LogicalSelectionToPhysical` & `SceneComposer`):**
  Thay vì tin mù quáng vào một hằng số `ScaleFactor` đơn lẻ của OS, tỷ lệ scale vật lý thực tế theo từng trục được suy trực tiếp từ kích thước thật của buffer ảnh chụp:
  $$s_x = \begin{cases} \dfrac{W_{\text{bmp}}}{W_{\text{virt}}} & \text{nếu } W_{\text{bmp}} > 0 \land W_{\text{virt}} > 0 \\ \text{ScaleFactor.Value} & \text{ngược lại} \end{cases}, \qquad s_y = \begin{cases} \dfrac{H_{\text{bmp}}}{H_{\text{virt}}} & \text{nếu } H_{\text{bmp}} > 0 \land H_{\text{virt}} > 0 \\ \text{ScaleFactor.Value} & \text{ngược lại} \end{cases}$$
  Khi đó vùng cắt ảnh vật lý `LogicalSelectionToPhysical(sel)` là:
  $$\text{physLeft} = \text{round}\big((sel.\text{Left} - X_0) \cdot s_x\big), \quad \text{physTop} = \text{round}\big((sel.\text{Top} - Y_0) \cdot s_y\big)$$
  $$\text{physRight} = \text{round}\big((sel.\text{Right} - X_0) \cdot s_x\big), \quad \text{physBottom} = \text{round}\big((sel.\text{Bottom} - Y_0) \cdot s_y\big)$$

#### Chứng minh tính bất biến (Zero-Drift Proof)
Giả sử người dùng đặt chuột tại $(x_{\text{ctrl}}, y_{\text{ctrl}})$ trên màn hình có độ phân giải kéo giãn bất kỳ:
1. Khung chọn vẽ trên `CaptureCanvas` tại:
   $$x_{\text{render}} = \Big(\big(X_0 + x_{\text{ctrl}} \tfrac{W_{\text{virt}}}{W_{\text{view}}}\big) - X_0\Big) \tfrac{W_{\text{view}}}{W_{\text{virt}}} = x_{\text{ctrl}} \quad \text{(Khớp chuột 100\%)}$$
2. Điểm ảnh được cắt ra từ `CaptureResult` khi xuất ảnh tại:
   $$x_{\text{bmp}} = \Big(\big(X_0 + x_{\text{ctrl}} \tfrac{W_{\text{virt}}}{W_{\text{view}}}\big) - X_0\Big) \cdot \tfrac{W_{\text{bmp}}}{W_{\text{virt}}} = \frac{x_{\text{ctrl}}}{W_{\text{view}}} \cdot W_{\text{bmp}}$$
   Chính xác bằng điểm ảnh của `cachedBitmap` mà `DrawImage` đã vẽ tại vị trí $x_{\text{ctrl}}$! **Dù màn hình đặt ở bất kỳ độ phân giải không chuẩn nào, hay `Avalonia.RenderScaling` có lệch với `ScreenEnumerator`, sai số giữa chuột, khung chọn và ảnh cắt ra luôn bằng 0!**

### 4.4. Sửa dịch gốc tọa độ Annotation trong `SceneComposer.renderExport` & `DimmingRenderer`

Trong `SceneComposer.renderExport` (`src/FShot.Rendering.Skia/Renderers/SceneComposer.fs`):
- Các `Annotation` đang mang tọa độ trong không gian `VirtualBounds` (có cộng gốc $(X_0, Y_0)$).
- Trước khi chuyển cho `AnnotationRenderer.renderAnnotation`:
  1. Dịch tọa độ của từng `Annotation` về hệ tọa độ cục bộ của màn hình (`localPoint = point - (X_0, Y_0)`, tái sử dụng `HitTesting.translateAnnotation (-X_0) (-Y_0) annotation`), **HOẶC** dịch `SKCanvas`:
     $$\text{canvas.Translate}\big(-\text{float32}(\text{physicalSelection.X} + X_0 \cdot s_x),\; -\text{float32}(\text{physicalSelection.Y} + Y_0 \cdot s_y)\big)$$
  2. Nếu $s_x \neq s_y$ (chế độ độ phân giải kéo giãn bất đối xứng hiếm gặp), áp dụng `SKCanvas.Scale(float32 (s_x / s), float32 (s_y / s))` để nét vẽ xuất ra khớp tuyệt đối với nét vẽ preview trên màn hình.
- Tương tự trong `SceneComposer.renderOverlay` và `DimmingRenderer.render`: luôn trừ gốc $(X_0, Y_0)$ trước khi nhân sang pixel của `SKCanvas`.

---

## 5. Thiết kế Hợp đồng Nền tảng & Điều chỉnh Chi tiết trên Từng OS

### 5.1. Mở rộng `ICaptureService` và `IOverlayWindowPositioner`

1. **Trong `FShot.Core.Domain.ICaptureService` (hoặc service mở rộng tương thích ngược):**
   Bổ sung phương thức chụp đóng băng đồng thời tất cả các màn hình thành danh sách độc lập (không tốn chi phí ghép nối thành 1 bức ảnh khổng lồ):
   ```fsharp
   /// Chụp đồng thời tất cả các màn hình đang hoạt động, trả về từng CaptureResult
   /// ở đúng độ phân giải vật lý và ScaleFactor riêng của từng màn hình.
   abstract CaptureAllScreensAsync: unit -> Async<Result<CaptureResult list, CaptureError>>
   ```
   *(Với các stub / test double, có thể cài đặt dễ dàng bằng cách map qua `IScreenEnumerator.GetScreens()` và gọi `CaptureScreenAsync`).*

2. **Trong `FShot.Platform.Abstractions.Platform.IOverlayWindowPositioner`:**
   Truyền đầy đủ `ScreenInfo` (hoặc `screenIndex: int option` kèm `logicalBounds` & `physicalBounds`) để mọi nền tảng có đủ thông tin cả Logical lẫn Physical mà không phải tự nhân `logicalBounds * scale` ở tầng UI:
   - Xóa đoạn tính nhẩm `physicalBounds = bounds * captureResult.ScaleFactor` bên trong `CaptureOverlayWindow.axaml.fs` (vốn gây lỗi nhân đôi trên Win32 & X11), thay bằng `targetScreen.PhysicalBounds` trực tiếp từ `ScreenInfo`!

### 5.2. Đặc tả Triển khai cho Từng Hệ Điều Hành

#### A. Windows (`FShot.Platform.Win32`)
1. **`ScreenEnumeration.fs`:**
   - Giữ `physRect = toDomainRect info.Monitor` làm **`PhysicalBounds`**.
   - Đọc `scale = getScaleFactor hMonitor` (`GetDpiForMonitor` với `MDT_EFFECTIVE_DPI`).
   - Tính **`VirtualBounds`** theo đúng đơn vị Logical DIP:
     `Width = physRect.Width / scale`, `Height = physRect.Height / scale`, `X = physRect.X / scale`, `Y = physRect.Y / scale`.
   - `getScreenContainingPoint` (dùng cho `GetCursorPos` trả tọa độ physical): kiểm tra `point` nằm trong **`s.PhysicalBounds`** thay vì `s.VirtualBounds`!
2. **`WgcCaptureService.fs` & `GraphicsCapture.fs` (GDI BitBlt):**
   - Dùng trực tiếp `int screen.PhysicalBounds.X`, `int screen.PhysicalBounds.Y`, `int screen.PhysicalBounds.Width`, `int screen.PhysicalBounds.Height` để tạo texture Direct3D11 / gọi `BitBlt` (bỏ hẳn phép nhân `VirtualBounds * s` gây tràn kích thước!).
   - Cài đặt `CaptureAllScreensAsync()`: duyệt danh sách `(hMonitor, ScreenInfo)` chụp độc lập từng màn hình ở native physical size, trả về `CaptureResult list` (không downscale, không ghép canvas!).
3. **`Win32OverlayPositioner.fs`:**
   - Gọi `SetWindowPos(handle, HWND_TOP, physX, physY, physW, physH, SWP_SHOWWINDOW | SWP_FRAMECHANGED)` bằng **`screen.PhysicalBounds`**.
   - Ngay khi cửa sổ chuyển sang màn hình $k$, Windows gửi `WM_DPICHANGED` cập nhật `Avalonia.TopLevel.RenderScaling = screen.ScaleFactor`, và `CaptureOverlayWindow` đồng bộ kích thước `RootCanvas` / `CaptureCanvas` khớp `this.ClientSize`.

#### B. macOS (`FShot.Platform.MacOS`)
1. **`MacScreenEnumerator.fs`:**
   - `CGDisplayBounds` trả tọa độ Top-Left Logical Points $\rightarrow$ gán vào **`VirtualBounds`**.
   - `BackingScaleFactor` lấy từ `NSScreen` $\rightarrow$ gán vào `ScaleFactor`.
   - Tính **`PhysicalBounds`** = `(VirtualBounds.X * s, VirtualBounds.Y * s, round(VirtualBounds.Width * s), round(VirtualBounds.Height * s))`.
2. **`MacCaptureService.fs`:**
   - Khi `fshot_macos_capture_display_sck` hoặc fallback `fshot_macos_capture_display_cg` trả về kích thước thực `(outW, outH)`:
     - Cập nhật `ScaleFactor` của `CaptureResult` theo tỷ lệ thực `float outW / detail.Info.VirtualBounds.Width` (nếu `outW > 0` và `VirtualBounds.Width > 0`), đồng thời cập nhật `PhysicalBounds` tương ứng để ngay cả các chế độ scaled không chuẩn hoặc fallback CoreGraphics trên macOS vẫn giữ tỷ lệ crop chính xác 100%.
   - Cài đặt `CaptureAllScreensAsync()`: tái sử dụng trực tiếp luồng `Async.Parallel` chụp song song tất cả `MacDisplayDetail` đã có sẵn trong `MacCaptureService`, trả thẳng danh sách `CaptureResult list` (bỏ qua bước `MacVirtualScreenStitcher.stitch` tốn CPU/RAM!).
3. **`MacOverlayWindowPositioner.fs`:**
   - Vì `CaptureOverlayWindow` giờ đây chỉ mở trên **duy nhất 1 màn hình $k$** đã chọn:
     - `fshot_macos_configure_overlay_window` đặt `NSWindow.frame` khít 100% `NSScreen` của màn hình $k$ (quy đổi Top-Left sang Bottom-Left qua `PrimaryHeight`), `makeKey = true`.
     - Hoàn toàn không còn bị *Displays have separate Spaces* cắt cụt, `window.backingScaleFactor` luôn khớp 100% với màn hình $k$, và `SafeAreaInsetTop` (vùng khuyết Notch trên MacBook) có thể dùng để đẩy nhẹ Toolbar xuống nếu vùng chọn chạm sát mép trên cùng của màn hình có Notch.

#### C. Linux — X11 & Wayland (`FShot.Platform.Linux`)
1. **Linux X11 (`X11ScreenEnumerator.fs`, `X11CaptureService.fs`, `X11OverlayPositioner.fs`):**
   - **Per-Monitor Scaling trên X11:** Ưu tiên đối chiếu với `Avalonia.Window.Screens` (khi tiến trình GUI đang chạy) để lấy đúng `Screen.Scaling` riêng của từng màn hình RandR; chỉ khi chạy CLI headless chưa khởi tạo Avalonia mới fallback về `GDK_SCALE` / `QT_SCALE_FACTOR` / `Xft.dpi`.
   - Lưu tọa độ gốc từ `XRRMonitorInfo` vào **`PhysicalBounds`** và `PhysicalBounds / scale` vào **`VirtualBounds`**.
   - **Bổ sung `XQueryPointer` vào `X11ScreenEnumerator.TryGetScreenAtCursor()`:** truy vấn `root_x, root_y` từ XServer và khớp với `s.PhysicalBounds` để xác định chính xác màn hình đang chứa chuột (thay cho `TODO` chỉ lấy `IsPrimary` hiện tại).
   - `X11CaptureService`: dùng trực tiếp `screen.PhysicalBounds` cho `XGetImage`, và cài đặt `CaptureAllScreensAsync()` mở 1 kết nối `Display` chụp lần lượt từng màn hình.
2. **Linux Wayland (`WaylandScreenEnumerator.fs`, `WaylandPortalCaptureService.fs`, `OverlayPositioner`):**
   - `WaylandScreenEnumerator`: lưu `AvaloniaScreenSnapshot.Bounds` vào **`PhysicalBounds`**, `Bounds / Scaling` vào **`VirtualBounds`**.
   - `WaylandPortalCaptureService.CaptureAllScreensAsync()`: gọi `org.freedesktop.portal.Screenshot` **đúng 1 lần duy nhất**, sau đó dùng `WaylandPortalBitmap.cropScreenCaptureResult` tách thành $N$ `CaptureResult` tương ứng với $N$ màn hình.
   - **Định vị `CaptureOverlayWindow` vào đúng màn hình $k$ trên Wayland / XWayland:**
     - Đặt `window.Position <- PixelPoint(int screen.PhysicalBounds.X, int screen.PhysicalBounds.Y)`.
     - Trong `X11OverlayPositioner` (áp dụng cho cả X11 và XWayland): gửi thêm ClientMessage EWMH **`_NET_WM_FULLSCREEN_MONITORS`** với bộ chỉ số `(k, k, k, k)` lên Root Window kèm `XMoveResizeWindow` theo `screen.PhysicalBounds` (chuẩn EWMH được cả GNOME Mutter và KDE KWin hỗ trợ để khóa cửa sổ fullscreen vào đúng màn hình $k$).

---

## 6. Thiết kế Giao diện & Trải nghiệm Bộ Chọn Màn Hình (`ScreenPickerWindow`)

### 6.1. Bố cục Thị giác (Visual Layout — Phong cách Kawaii F-Shot)

Khi có $N \ge 2$ màn hình và `MultiMonitorCaptureMode = "ask"`, cửa sổ `ScreenPickerWindow` xuất hiện **tại chính giữa màn hình đang chứa con trỏ chuột (`hostScreen`)** để người dùng không phải đảo mắt tìm popup hay rê chuột đi xa:

```text
┌──────────────────────────────────────────────────────────────────────┐
│  📷 Chọn màn hình để chụp                                      [✕]  │
│  Nhấn chuột hoặc bấm phím số [1]–[2] · Enter chọn nhanh · Esc hủy   │
│                                                                      │
│   ┌─────────────────────────┐    ┌───────────────────────────────┐   │
│   │ [1] ★ Chính             │    │ [2] 🖱 Đang có chuột          │   │
│   │ ┌─────────────────────┐ │    │ ┌───────────────────────────┐ │   │
│   │ │                     │ │    │ │                           │ │   │
│   │ │   Ảnh Preview Thật  │ │    │ │     Ảnh Preview Thật      │ │   │
│   │ │   (Freeze-Frame)    │ │    │ │     (Freeze-Frame)        │ │   │
│   │ └─────────────────────┘ │    │ └───────────────────────────┘ │   │
│   │ Built-in Retina Display │    │ DELL U2723QE                  │   │
│   │ 3024 × 1964  ·  200%    │    │ 2560 × 1440  ·  125%          │   │
│   └─────────────────────────┘    └───────────────────────────────┘   │
│                                    ▲ Viền sáng UiColor (Focused)     │
└──────────────────────────────────────────────────────────────────────┘
```

### 6.2. Thuật toán Dựng Sơ đồ Không gian Tương đối (Proportional Spatial Map)

Để người dùng có 2, 3 hoặc 4 màn hình (kể cả màn hình đặt bên trái tọa độ âm `X < 0`, đặt phía trên `Y < 0`, hoặc màn hình xoay dọc `9:16`) nhận biết ngay màn hình nào là màn hình nào:

1. Tính hình chữ nhật bao tổng `unionRect` từ `VirtualBounds` của tất cả $N$ màn hình.
2. Quy đổi `VirtualBounds` của từng màn hình vào khung vẽ bản đồ có kích thước tối đa (ví dụ: `maxMapWidth = 620 DIP`, `maxMapHeight = 320 DIP`) theo hệ số co đồng nhất:
   $$k_{\text{map}} = \min\left(\frac{\text{maxMapWidth}}{\text{unionRect.Width}},\; \frac{\text{maxMapHeight}}{\text{unionRect.Height}}\right)$$
3. Áp ngưỡng kích thước thẻ tối thiểu (`minCardW = 160 DIP`, `minCardH = 110 DIP`) và khoảng hở `gap = 10 DIP` giữa các thẻ kề nhau để ảnh thumbnail, số thứ tự `[1]`, tên màn hình và thông số `W × H · Scale%` luôn đọc rõ ràng ngay cả khi một màn hình nhỏ ghép cạnh màn hình siêu rộng (Ultrawide `32:9`).
4. **Tạo Thumbnail siêu nhẹ:**
   - Từ `CaptureResult` gốc (ví dụ `3840×2160` ~ 33MB), dùng `SkiaSharp` resize xuống `WriteableBitmap` / `Avalonia.Media.Imaging.Bitmap` kích thước ~`320px` chiều ngang (~200KB) để vẽ lên thẻ mượt ở 60fps mà không ngốn bộ nhớ GPU.

### 6.3. Thiết kế Tương tác Chuột & Bàn phím (0.2 giây thao tác)

| Thao tác của Người dùng | Hành vi của `ScreenPickerWindow` |
| :--- | :--- |
| **Mặc định khi vừa mở** | Cửa sổ xuất hiện tại tâm màn hình chứa con trỏ chuột (`hostScreen`); thẻ của `hostScreen` được **chọn sẵn (Focused)** với viền sáng `UiColor` (`#38BDF8`). |
| **Nhấn `Enter` hoặc `Space`** | Chấp nhận ngay màn hình đang Focused (nếu chưa đổi focus thì chụp ngay màn hình đang có chuột!). |
| **Nhấn phím số `1`..`9` hoặc `NumPad1`..`NumPad9`** | Chọn ngay lập tức màn hình có thứ tự tương ứng (`Index = key - 1`) nếu $1 \le \text{số} \le N$. |
| **Nhấn phím mũi tên `←` `→` `↑` `↓` hoặc `Tab`** | Di chuyển khung Focus sang thẻ màn hình lân cận theo hướng tương ứng (hoặc xoay vòng qua `Tab`). |
| **Rê chuột (Hover) lên thẻ** | Đổi hiệu ứng sáng nhẹ + cập nhật Focus sang thẻ đó, con trỏ đổi thành `Hand`. |
| **Click chuột trái vào thẻ** | Xác nhận chọn ngay màn hình đó và chuyển sang `CaptureOverlayWindow`. |
| **Nhấn `Esc` / Click nút `[✕]`** | Đóng popup, hủy phiên chụp, giải phóng toàn bộ mảng `Pixels` của $N$ màn hình. |

> [!TIP]
> Lưu ý: Không tự động hủy khi `Deactivated` vô tình trong 100ms đầu tiên lúc chuyển focus từ Tray Menu trên macOS/Linux, tránh lỗi popup vừa hiện đã tự tắt khi khay hệ thống trả lại focus trễ.

---

## 7. Thiết kế Cấu hình (`AppConfig`) & Đa Ngôn Ngữ (`vi` · `en` · `ja`)

### 7.1. Bổ sung trường `MultiMonitorCaptureMode` vào `AppConfig` & `ConfigSnapshot`

Trong `src/FShot.Core/Domain/Config.fs`:

- **Kiểu giá trị (chuỗi chuẩn hóa trong JSON để tương thích ngược 100% giống `CaptureBackend` và `UiLanguage`):**
  - `"ask"` *(Mặc định)*: Khi có từ 2 màn hình trở lên, hiển thị `ScreenPickerWindow` kèm ảnh preview đóng băng để người dùng chọn màn hình.
  - `"cursor"`: Tự động chọn và mở overlay trên màn hình đang chứa con trỏ chuột (không hiện popup).
- **JSON Schema (`config.json`):**
  ```json
  {
    "multiMonitorCaptureMode": "ask"
  }
  ```
- **Tương thích ngược:** `AppConfigJsonConverter.Read` tự động gán `"ask"` khi đọc file `config.json` của các phiên bản cũ chưa có trường `multiMonitorCaptureMode`.

### 7.2. Giao diện trong `SettingsWindow` (Tab 1: *Cài đặt chung*)

Thêm một mục `ComboBox` rõ ràng trong `SettingsWindow.axaml` (Tab *Cài đặt chung*):
- **Nhãn:** `Chụp tương tác khi có nhiều màn hình` (`settings.general.multiMonitorMode`)
- **2 Lựa chọn:**
  1. `"ask"` — `Hiện bảng chọn màn hình kèm ảnh xem trước` (`settings.general.multiMonitorAsk`)
  2. `"cursor"` — `Tự động chụp màn hình đang có con trỏ chuột` (`settings.general.multiMonitorCursor`)

### 7.3. Bảng Khóa Đa Ngôn Ngữ (`vi.json`, `en.json`, `ja.json`)

Tuân thủ nghiêm ngặt bộ kiểm thử `LocalizationTests.fs` (`UT-L10N-04`, `UT-L10N-05`, `UT-L10N-06` — không viết cứng chữ tiếng Việt trong `.axaml`, đồng bộ 100% khóa và placeholder `{0}` ở cả 3 ngôn ngữ):

| Khóa (`Key`) | Tiếng Việt (`vi.json`) | English (`en.json`) | 日本語 (`ja.json`) |
| :--- | :--- | :--- | :--- |
| `picker.title` | `Chọn màn hình để chụp` | `Choose a monitor to capture` | `撮影する画面を選択` |
| `picker.subtitle` | `Nhấp chuột hoặc nhấn phím số 1–{0} · Enter để chọn · Esc để hủy` | `Click or press 1–{0} · Enter to confirm · Esc to cancel` | `クリックまたは数字キー 1–{0} · Enter で決定 · Esc でキャンセル` |
| `picker.primaryBadge` | `Chính` | `Primary` | `メイン` |
| `picker.cursorBadge` | `Đang có chuột` | `Cursor here` | `カーソル位置` |
| `picker.resolutionFormat` | `{0} × {1} · {2}%` | `{0} × {1} · {2}%` | `{0} × {1} · {2}%` |
| `settings.general.multiMonitorMode` | `Khi chụp trên nhiều màn hình` | `Multi-monitor interactive capture` | `マルチモニター撮影時の動作` |
| `settings.general.multiMonitorAsk` | `Hiện bảng chọn màn hình kèm ảnh xem trước` | `Ask which monitor to capture (with preview)` | `プレビュー付きで画面を選択する` |
| `settings.general.multiMonitorCursor` | `Tự động chụp màn hình đang có con trỏ chuột` | `Automatically capture monitor under cursor` | `カーソルのある画面を自動的に撮影する` |

---

## 8. Kiểm chứng Tương thích với Các Tính năng Hiện có

| Tính năng hiện có | Đánh giá tương thích với Thiết kế mới |
| :--- | :--- |
| **1. Chụp Đóng Băng (`Freeze-Frame` Menu Taskbar / Context Menu)** | **Bảo toàn 100%.** `CaptureAllScreensAsync()` chạy trước khi `ScreenPickerWindow` được `Show()`. Mọi menu tạm trên tất cả màn hình đều đã nằm trong buffer RAM. |
| **2. Công cụ Nhập chữ (`TextTool` / `TextBox` / Bộ gõ Tiếng Việt IME)** | **Bảo toàn & Chính xác hơn.** `CaptureOverlayWindow` giữ nguyên `RootCanvas`, `ShowInTaskbar = true`, `Topmost = true`, `Activate()` và `Focus()`. `ShowTextInput` đặt `TextBox` theo `ToControlPoint` (Logical DIP) nay khớp 100% với vị trí `drawAnnotation` của `Tool.Text` sau khi bỏ nhân thừa `scale`! |
| **3. Cửa sổ Ghim (`PinWindow`) trên Màn hình phụ Mixed-DPI** | **Được sửa lỗi định vị.** Khi bấm Pin trên màn hình $k$, vị trí `PixelPoint` của `PinWindow` được tính từ `ScreenInfo` của màn hình $k$ (`PhysicalBounds.TopLeft + localDip * ScaleFactor` trên Win32/Linux; `VirtualBounds.TopLeft + localDip` trên macOS), giúp ảnh ghim nổi đúng tại chỗ vùng chọn thay vì nhảy sang màn hình khác. |
| **4. Menu Khay `"Chụp theo màn hình -> Màn hình k"` & `LauncherWindow`** | **Thống nhất luồng.** Đi thẳng vào `CaptureScreenAsync(k)` và mở `CaptureOverlayWindow` với `TargetScreen = Some screen_k` (không hiện lại popup, nhưng hưởng trọn bộ sửa lỗi tọa độ DPI). |
| **5. Phím nóng `CaptureScreenAtCursor` & CLI Headless (`fshot full`, `fshot screen -n k`)** | **Hoạt động chính xác hơn.** `TryGetScreenAtCursor()` trên Windows (`PhysicalBounds`) và Linux X11 (`XQueryPointer` + `PhysicalBounds`) nhận diện đúng màn hình chứa chuột ở mọi mức scale DPI. |

---

## 9. Kế hoạch Triển khai Theo Giai đoạn & Ma trận Kiểm thử (Implementation Roadmap)

Khi chuyển sang giai đoạn code sau khi chốt thiết kế này, lộ trình thực hiện chia làm **5 bước độc lập, an toàn, dễ kiểm thử**:

### Bước 1 — Chuẩn hóa Hợp đồng Core & Platform Abstractions
- Thêm `PhysicalBounds: Rect` vào `ScreenInfo` (`FShot.Platform.Abstractions`).
- Thêm `CaptureAllScreensAsync` vào `ICaptureService` (`FShot.Core`) và cập nhật `LogicalSelectionToPhysical` dùng tỷ lệ thực $(s_x, s_y) = (W_{\text{bmp}} / W_{\text{virt}}, H_{\text{bmp}} / H_{\text{virt}})$.
- Bổ sung `MultiMonitorCaptureMode` vào `AppConfig` & `ConfigSnapshot` (`FShot.Core`).

### Bước 2 — Sửa Tầng Liệt kê Màn hình, Chụp & Định vị Cửa sổ trên cả 3 OS
- **Windows (`FShot.Platform.Win32`):** Sửa `ScreenEnumeration.fs` tách `PhysicalBounds` (`rcMonitor`) và `VirtualBounds` (`rcMonitor / scale`); sửa `WgcCaptureService`, `WindowsCaptureService`, `Win32OverlayPositioner` và `Win32ScreenEnumerator.TryGetScreenAtCursor` dùng `PhysicalBounds`; cài đặt `CaptureAllScreensAsync`.
- **macOS (`FShot.Platform.MacOS`):** Cập nhật `MacScreenEnumerator` điền `PhysicalBounds`; cập nhật `MacCaptureService` hiệu chuẩn `ScaleFactor` từ `(outW, outH)` thực tế và cài đặt `CaptureAllScreensAsync` song song không qua stitcher.
- **Linux (`FShot.Platform.Linux`):** Cập nhật `X11ScreenEnumerator` (per-monitor scaling từ Avalonia `Screens` + `XQueryPointer` cho `TryGetScreenAtCursor`) và `X11CaptureService` (`PhysicalBounds` + `CaptureAllScreensAsync`); cập nhật `WaylandScreenEnumerator`, `WaylandPortalCaptureService` (`CaptureAllScreensAsync` qua 1 lần gọi Portal + slice) và `X11OverlayPositioner` (bổ sung `_NET_WM_FULLSCREEN_MONITORS`).

### Bước 3 — Sửa Lỗi Nhân đôi `Scale` & Dịch gốc `VirtualBounds` trong Skia và `CaptureCanvas`
- **`SceneComposer.fs` & `DimmingRenderer.fs`:** Dịch gốc `(-VirtualBounds.X, -VirtualBounds.Y)` khi vẽ overlay và khi xuất ảnh `renderExport`.
- **`CaptureCanvas.axaml.fs` & `CaptureOverlayWindow.axaml.fs`:**
  - Đồng bộ kích thước `RootCanvas` / `CaptureCanvas` theo `Window.ClientSize` thực tế.
  - Áp dụng công thức tự hiệu chuẩn `ToVirtualPoint` / `ToControlPoint` / `ToControlRect`.
  - Xóa toàn bộ phép nhân thừa `* scale` trên `Avalonia.DrawingContext` (`RenderDimming`, `RenderSelectionOverlay`, `Toolbar.bounds`, `RenderGeometryBadge`, `RenderSelectedAnnotation`, `SelectionCenterPoint`, `drawAnnotation`) và bổ sung `ToControlPoint` cho toàn bộ các công cụ vẽ trong `drawAnnotation`.
  - Sửa công thức `PixelPoint` cho `PinWindow` trong `ExecutePin`.
  - Hỗ trợ `ShowPreCapturedOverlayAsync(targetScreen, captureResult)` để mở overlay 0ms từ ảnh đã chụp sẵn.

### Bước 4 — Xây dựng `ScreenPickerWindow`, Cài đặt & Đa ngôn ngữ
- Tạo `ScreenPickerWindow.axaml` + `ScreenPickerWindow.axaml.fs` (thuật toán bố cục không gian tương đối, render thumbnail nhẹ, phím tắt `1..9`, `Arrow/Tab`, `Enter`, `Esc`, định vị tại tâm màn hình có chuột).
- Tích hợp điều phối chọn màn hình vào `App.axaml.fs`.
- Thêm tùy chọn `MultiMonitorCaptureMode` vào `SettingsWindow` và cập nhật đủ 3 file ngôn ngữ `vi.json`, `en.json`, `ja.json`.

### Bước 5 — Kiểm thử Đơn vị (Automated Unit Tests) & Kiểm thử Thực tế Đa OS
- **Unit Tests bắt buộc:**
  - Test công thức `LogicalSelectionToPhysical` với màn hình phụ (`X = 1920, Y = -240`), fractional scaling (`1.25`, `1.5`, `1.75`, `2.0`) và độ phân giải custom bất đối xứng (`2560×1440` hiển thị trên khung `1680×1050`).
  - Test `SceneComposer.renderExport` trên màn hình thứ 2 (`VirtualBounds.X = 1920, Scale = 2.0`) có vẽ `Line`, `Arrow`, `Rectangle`, `Text`, `CircleCounter` — xác minh pixel nét vẽ nằm đúng bên trong ảnh crop.
  - Test thuật toán dựng bố cục thẻ màn hình `ScreenPickerLayout` (2 màn ngang, 3 màn hình chữ L tọa độ âm, màn dọc + màn ngang).
  - Test tuần tự hóa `AppConfig` (`multiMonitorCaptureMode`) & bộ test `LocalizationTests` cho cả 3 ngôn ngữ.
- **Ma trận nghiệm thu thực tế trên 3 OS:**
  - **macOS:** MacBook Retina (`200%`) + Màn hình rời đặt cả độ phân giải *Default* lẫn *Scaled (More Space / Larger Text)*.
  - **Windows:** Màn 1 (`150%` hoặc `125%`) + Màn 2 (`100%` hoặc độ phân giải không chuẩn), kiểm tra cả backend `WGC` và `GDI`.
  - **Linux:** Cấu hình 2 màn hình khác độ phân giải trên cả phiên `X11` và `Wayland` (GNOME / KDE).
