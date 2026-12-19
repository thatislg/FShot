namespace FShot.Platform.Linux.Wayland

open FShot.Core.Domain
open FShot.Platform.Abstractions.Screen

/// Một "surface" overlay cho một màn hình trên Wayland (Mô hình 2 trong 01_04_OverlayHostStrategy.md).
/// Chứa ảnh đã cắt + màn hình đích để UI mở một `CaptureOverlayWindow` FullScreen trên đúng `Screen`.
type WaylandOverlaySlice =
    {
      /// Màn hình đích.
      Screen: ScreenInfo
      /// Kết quả chụp đã cắt cho màn hình này (Pixels là ảnh ghép gốc, VirtualBounds = Screen.VirtualBounds).
      Capture: CaptureResult
    }

/// Trạng thái của một surface trong phiên điều phối đa màn hình.
type OverlaySurfaceState =
    /// Hiển thị freeze-frame mờ + con trỏ chữ thập.
    | Idle
    /// Đang kéo vùng chọn.
    | Selecting
    /// Đã chốt vùng chọn, hiện toolbar chú thích.
    | Selected
    /// Đang vẽ chú thích.
    | Annotating

/// Trạng thái phiên điều phối N cửa sổ overlay (`OverlayCoordinatorSession`).
type OverlayCoordinatorSession =
    {
      /// Trạng thái từng surface theo chỉ số màn hình.
      Surfaces: Map<int, OverlaySurfaceState>
      /// Màn hình đang giữ ActiveSurface (None khi chưa màn hình nào active).
      ActiveSurface: int option
    }

/// Kết quả một sự kiện điều phối: tiếp tục phiên hay kết thúc (đóng đồng loạt N cửa sổ).
type OverlaySessionEventResult =
    | Continue of session: OverlayCoordinatorSession
    /// Kết thúc phiên — UI đóng toàn bộ N cửa sổ ngay lập tức.
    | Completed

/// Điều phối overlay đa màn hình trên Wayland (freeze-frame + đồng bộ ActiveSurface).
/// Phần thuần (pure) — không I/O, unit-test được. Phần mở N cửa sổ `CaptureOverlayWindow`
/// FullScreen nằm ở FShot.UI (không phụ thuộc ngược).
/// Xem tài liệu 06_03_WaylandOverlayAndShortcuts.md, mục 1.
module WaylandMultiMonitorCoordinator =

    /// Cắt ảnh ghép (composite `CaptureResult` từ `CaptureVirtualScreenAsync`) thành N slice
    /// tương ứng từng màn hình, giữ nguyên thứ tự. Mỗi slice dùng lại `Pixels` gốc (không copy dữ liệu)
    /// và đặt `VirtualBounds = Screen.VirtualBounds` để `LogicalSelectionToPhysical` crop đúng pixel 1:1.
    let sliceComposite (composite: CaptureResult) (screens: ScreenInfo list) : WaylandOverlaySlice list =
        if List.isEmpty screens then
            []
        else
            let totalBounds = WaylandScreenSliceMapper.computeTotalBounds screens
            screens
            |> List.map (fun screen ->
                let slice = WaylandScreenSliceMapper.sliceForScreen totalBounds composite.Width composite.Height screen
                {
                  Screen = screen
                  Capture =
                    {
                      Pixels = composite.Pixels
                      Width = slice.SrcWidth
                      Height = slice.SrcHeight
                      Stride = composite.Stride
                      PixelFormat = composite.PixelFormat
                      VirtualBounds = screen.VirtualBounds
                      ScaleFactor = slice.ScaleFactor
                      ScreenIndex = screen.Index
                    }
                })

    /// Tạo phiên với N màn hình (theo chỉ số), tất cả `Idle`, chưa có ActiveSurface.
    let startSession (screenIndexes: int list) : OverlayCoordinatorSession =
        {
          Surfaces = screenIndexes |> List.map (fun i -> i, Idle) |> Map.ofList
          ActiveSurface = None
        }

    /// Xử lý nhấn chuột (`PointerPressed`) trên màn hình `k`:
    /// `k` trở thành ActiveSurface (`Selecting`); mọi màn hình khác quay về `Idle`.
    let pointerPressed (k: int) (session: OverlayCoordinatorSession) : OverlaySessionEventResult =
        if Map.containsKey k session.Surfaces then
            let surfaces =
                session.Surfaces
                |> Map.map (fun i _ -> if i = k then Selecting else Idle)
            Continue { Surfaces = surfaces; ActiveSurface = Some k }
        else
            Continue session

    /// Xác nhận vùng chọn đã chốt trên màn hình active → `Selected`.
    let commitSelection (k: int) (session: OverlayCoordinatorSession) : OverlaySessionEventResult =
        match session.ActiveSurface with
        | Some active when active = k ->
            Continue { session with Surfaces = Map.add k Selected session.Surfaces }
        | _ -> Continue session

    /// Bắt đầu vẽ chú thích trên màn hình active → `Annotating`.
    let startAnnotation (k: int) (session: OverlayCoordinatorSession) : OverlaySessionEventResult =
        match session.ActiveSurface with
        | Some active when active = k ->
            Continue { session with Surfaces = Map.add k Annotating session.Surfaces }
        | _ -> Continue session

    /// Hoàn tất hành động xuất (Copy/Save/Pin) hoặc Esc → đóng đồng loạt N cửa sổ.
    let complete (_session: OverlayCoordinatorSession) : OverlaySessionEventResult =
        Completed
