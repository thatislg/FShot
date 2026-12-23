# OverlayHostStrategy — Chiến lược Hiển thị & Định vị Cửa sổ Overlay Đa nền tảng

> Tài liệu này thiết kế lớp trừu tượng điều khiển cửa sổ chụp (`CaptureOverlayWindow`), giải quyết sự khác biệt căn bản giữa không gian tọa độ Virtual Desktop (Win32, X11) và mô hình cô lập cửa sổ của Wayland.

---

## 1. Vấn đề Kỹ thuật Hiện tại trong `CaptureOverlayWindow`

Trong `src/FShot.UI/Windows/CaptureOverlayWindow.axaml.fs`, để cửa sổ borderless phủ kín đa màn hình (bao gồm màn hình có tọa độ âm `X < 0, Y < 0` và mixed-DPI), code hiện tại đang:
1. Nhúng trực tiếp module `Win32Overlay` chứa P/Invoke `user32.dll` (`SetWindowPos`, `MoveWindow`, `GetWindowRect`).
2. Dùng reflection lấy `HWND` từ `Window.PlatformImpl.Handle` khi sự kiện `Opened` kích hoạt để ép vị trí vật lý.

Cách tiếp cận này **không chạy được trên Linux**:
- Trên **X11**, handle của cửa sổ là X11 `Window` (`XID`), cần cấu hình Window Type / EWMH atoms (`_NET_WM_STATE_ABOVE`, bypass compositor) hoặc dùng tọa độ X11.
- Trên **Wayland**, giao thức `xdg-shell` **từ chối hoàn toàn** mọi yêu cầu tự đặt tọa độ `(X, Y)` toàn cục từ phía ứng dụng và không cho phép một cửa sổ đơn lẻ trải dài qua nhiều màn hình.

---

## 2. Hai Mô hình Hiển thị Overlay (Overlay Hosting Modes)

```mermaid
flowchart LR
    subgraph Mode1 ["Mô hình 1: Single Virtual-Desktop Surface (Win32 & X11)"]
        VD["1 CaptureOverlayWindow duy nhất\nPhủ toàn bộ VirtualBounds (X, Y, W, H)"]
    end

    subgraph Mode2 ["Mô hình 2: Per-Monitor Fullscreen Surfaces (Wayland)"]
        M1["CaptureOverlayWindow #0\nFullscreen trên Screen 0"]
        M2["CaptureOverlayWindow #1\nFullscreen trên Screen 1"]
        Coord["WaylandOverlayCoordinator\nĐồng bộ đóng/mở & vùng chọn active"]
        Coord --> M1
        Coord --> M2
    end
```

### Mô hình 1 — Single Virtual-Desktop Window (Dùng cho Windows & Linux X11)
- Chụp một bitmap toàn bộ Virtual Screen (`CaptureVirtualScreenAsync`).
- Mở **1 cửa sổ `CaptureOverlayWindow`** không viền, topmost, đặt vị trí khớp `VirtualBounds`.
- Cho phép người dùng kéo vùng chọn xuyên qua ranh giới giữa 2 màn hình liền kề.

### Mô hình 2 — Per-Monitor Fullscreen Coordinator (Dùng cho Linux Wayland)
- Chụp toàn màn hình một lần duy nhất qua Portal (`CaptureVirtualScreenAsync`) **trước** khi mở bất kỳ cửa sổ nào (đảm bảo thời điểm freeze-frame đồng bộ trên mọi màn hình).
- Bộ điều phối cắt (slice) hoặc ánh xạ viewport của bitmap gốc tương ứng với từng màn hình trong `Window.Screens.All`.
- Mở **N cửa sổ `CaptureOverlayWindow`** ở chế độ `WindowState.FullScreen`, mỗi cửa sổ gắn với một màn hình cụ thể.
- Khi người dùng bắt đầu nhấn chuột kéo vùng chọn trên màn hình `i`:
  - Màn hình `i` trở thành màn hình active (hiển thị vùng sáng, handles, toolbar chú thích).
  - Các màn hình `j ≠ i` giữ trạng thái phủ mờ tĩnh (dimmed freeze-frame); nếu người dùng click sang màn hình `j` khi chưa khóa chú thích, vùng chọn có thể chuyển sang màn hình `j`.
  - Khi xác nhận xuất ảnh (Copy / Save / Pin / Esc), bộ điều phối đóng đồng loạt cả N cửa sổ.

---

## 3. Hợp đồng `IOverlayWindowPositioner` (Ranh giới UI)

Để `CaptureOverlayWindow` không chứa bất kỳ mã P/Invoke hệ điều hành nào:

1. **Tách `IOverlayWindowPositioner`:**
   - Nhận tham chiếu handle nền tảng trừu tượng (`nativeint` + tên descriptor từ `Window.TryGetPlatformHandle()`, không dùng reflection).
   - `ApplyVirtualBounds(platformHandle: IPlatformHandle option, logicalBounds: Rect, physicalBounds: Rect) : unit`
     - **Win32 implementation:** Gọi `SetWindowPos` với tọa độ physical pixel như logic đã kiểm chứng ở Phase 1.
     - **X11 implementation:** Đặt `_NET_WM_WINDOW_TYPE_DOCK` / `_NET_WM_STATE_ABOVE` hoặc `XMoveResizeWindow` để vượt qua giới hạn thanh panel trên GNOME/KDE/XFCE X11.
     - **Wayland implementation:** Không can thiệp tọa độ tuyệt đối; ủy quyền cho `WindowState.FullScreen` trên target `Screen` tương ứng.
2. **Tiêm `ICaptureService` và `IScreenEnumerator` vào `CaptureOverlayWindow`:**
   - Xóa dòng khởi tạo cứng `new CompositeCaptureService()` và `ScreenEnumeration.getScreens()` bên trong `CaptureOverlayWindow.ShowOverlayAsync()`.
   - `CaptureOverlayWindow` nhận `PlatformServices` (hoặc `CaptureResult` đã chụp sẵn từ `OverlaySessionLauncher`) để dễ dàng tái sử dụng cho cả Mô hình 1 lẫn Mô hình 2 và thuận tiện cho headless UI test.

---

## 4. Cập nhật Kiến trúc Thống nhất Đa Màn Hình & Đa DPI (Windows · macOS · Linux)

> **Bản sửa đổi kiến trúc (Supersedes Mô hình 1 & Mô hình 2 cho chụp tương tác GUI đa màn hình):**  
> Xem tài liệu đặc tả đầy đủ tại `docs/MultiMonitor_ScreenPicker_And_PerScreen_DPI_Design.md`.

Thực tế vận hành trên cấu hình **≥ 2 màn hình có độ phân giải và tỷ lệ DPI khác nhau (hoặc độ phân giải tùy chỉnh không phải Recommended)** cho thấy việc ép 1 cửa sổ trải qua nhiều màn hình (Mô hình 1) hoặc mở đồng loạt $N$ cửa sổ fullscreen (Mô hình 2) gặp giới hạn hệ thống trên cả 3 OS:
- **Windows (`PerMonitorV2`):** Một `HWND` trải qua 2 màn hình khác DPI chỉ mang 1 `RenderScaling` duy nhất tại một thời điểm, gây lệch quy đổi tọa độ chuột trên màn hình còn lại.
- **macOS (`AppKit`):** Chế độ mặc định *Displays have separate Spaces* cắt cụt cửa sổ ở ranh giới màn hình và 1 `NSWindow` chỉ có 1 `backingScaleFactor`.
- **Linux (`X11` & `Wayland`):** Giao thức `xdg-shell` trên Wayland không cho phép cửa sổ trải qua nhiều `wl_output`, và fractional scaling khác nhau giữa các màn hình làm lệch hệ số nhân nếu gộp chung 1 bề mặt.

### Mô hình 3 (Thống nhất trên cả 3 OS) — Freeze-Frame Screen Picker + Single-Monitor Targeted Overlay
1. **Khi máy chỉ có 1 màn hình ($N = 1$):** Chụp thẳng màn hình đó (`CaptureScreenAsync(0)`) và mở 1 `CaptureOverlayWindow` phủ khít màn hình đó.
2. **Khi máy có nhiều màn hình ($N \ge 2$):**
   - **Chế độ mặc định (`multiMonitorCaptureMode = "ask"`):** Gọi `CaptureAllScreensAsync()` để **chụp đóng băng đồng thời tất cả $N$ màn hình vào RAM trước** (giữ nguyên menu tạm thời), sau đó mở `ScreenPickerWindow` tại trung tâm màn hình đang chứa con trỏ chuột (hiển thị sơ đồ vị trí + ảnh preview thu nhỏ thực tế + phím số `1..N`). Khi người dùng chọn màn hình $k$, giải phóng buffer các màn hình khác và mở **duy nhất 1 `CaptureOverlayWindow` trên màn hình $k`** trong **0ms** từ `CaptureResult` đã chụp sẵn.
   - **Chế độ chụp nhanh (`multiMonitorCaptureMode = "cursor"`):** Tự động xác định màn hình chứa chuột qua `TryGetScreenAtCursor()`, chụp riêng màn hình đó và mở `CaptureOverlayWindow` phủ khít màn hình đó.
3. **Định vị & Tọa độ trên màn hình đích $k$:**
   - `IOverlayWindowPositioner` dùng trực tiếp `ScreenInfo.PhysicalBounds` (trên Win32 `SetWindowPos`, Linux X11/XWayland `XMoveResizeWindow` + `_NET_WM_FULLSCREEN_MONITORS`) hoặc `ScreenInfo.VirtualBounds` đổi sang Bottom-Left (trên macOS `NSWindow.setFrame`), đảm bảo `TopLevel.RenderScaling`, tọa độ con trỏ chuột, lớp vẽ `CaptureCanvas` (Logical DIP) và vùng cắt `LogicalSelectionToPhysical` khớp tuyệt đối **1:1 từng pixel**.
