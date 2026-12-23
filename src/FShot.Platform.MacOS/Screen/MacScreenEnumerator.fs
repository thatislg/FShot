namespace FShot.Platform.MacOS.Screen

open System
open FShot.Core.Geometry
open FShot.Platform.Abstractions.Screen
open FShot.Platform.MacOS

/// Thông tin chi tiết màn hình macOS kèm `CGDirectDisplayID`, notch (`SafeAreaInsetTop`)
/// và vùng làm việc (`VisibleBounds` theo hệ tọa độ Top-Left logical points).
type MacDisplayDetail =
    {
      Info: ScreenInfo
      DisplayId: uint32
      SafeAreaInsetTop: float
      VisibleBounds: Rect
    }

/// Hàm quy đổi hệ tọa độ thuần túy giữa CoreGraphics (Top-Left, trục Y xuống)
/// và AppKit (Bottom-Left, trục Y lên).
/// Xem tài liệu 02_01_ScreenEnumerationAndCoordinates.md, mục 1.
module MacCoordinateConversion =

    /// Quy đổi tọa độ Y của một hình chữ nhật từ Top-Left (CoreGraphics) sang Bottom-Left (AppKit).
    /// Luôn dùng `primaryHeight` của màn hình chính (origin = (0, 0)), không dùng chiều cao màn phụ.
    let topLeftToBottomLeftY (primaryHeight: float) (yTopLeft: float) (height: float) : float =
        primaryHeight - (yTopLeft + height)

    /// Quy đổi tọa độ Y của một hình chữ nhật từ Bottom-Left (AppKit) sang Top-Left (CoreGraphics).
    /// Luôn dùng `primaryHeight` của màn hình chính (origin = (0, 0)), không dùng chiều cao màn phụ.
    let bottomLeftToTopLeftY (primaryHeight: float) (yBottomLeft: float) (height: float) : float =
        primaryHeight - (yBottomLeft + height)

    /// Quy đổi `Rect` từ hệ Top-Left (CoreGraphics / Avalonia) sang Bottom-Left (AppKit).
    let rectTopLeftToBottomLeft (primaryHeight: float) (rect: Rect) : Rect =
        {
          X = rect.X
          Y = topLeftToBottomLeftY primaryHeight rect.Y rect.Height
          Width = rect.Width
          Height = rect.Height
        }

    /// Quy đổi `Rect` từ hệ Bottom-Left (AppKit) sang Top-Left (CoreGraphics / Avalonia).
    let rectBottomLeftToTopLeft (primaryHeight: float) (rect: Rect) : Rect =
        {
          X = rect.X
          Y = bottomLeftToTopLeftY primaryHeight rect.Y rect.Height
          Width = rect.Width
          Height = rect.Height
        }

    /// Tính bounding box bao phủ toàn bộ màn hình (hỗ trợ tọa độ âm X/Y).
    let computeVirtualBounds (screens: ScreenInfo list) : Rect =
        match screens with
        | [] ->
            {
              X = 0.0
              Y = 0.0
              Width = 0.0
              Height = 0.0
            }
        | first :: rest ->
            let minX, minY, maxX, maxY =
                rest
                |> List.fold
                    (fun (lx, ty, rx, by) s ->
                        (Math.Min(lx, s.VirtualBounds.Left),
                         Math.Min(ty, s.VirtualBounds.Top),
                         Math.Max(rx, s.VirtualBounds.Right),
                         Math.Max(by, s.VirtualBounds.Bottom)))
                    (first.VirtualBounds.Left,
                     first.VirtualBounds.Top,
                     first.VirtualBounds.Right,
                     first.VirtualBounds.Bottom)

            {
              X = minX
              Y = minY
              Width = maxX - minX
              Height = maxY - minY
            }

    /// Tìm màn hình chứa điểm logical `point` (theo hệ Top-Left).
    let findScreenContaining (screens: ScreenInfo list) (point: Point) : ScreenInfo option =
        screens |> List.tryFind (fun s -> s.Contains(point))

/// Bộ liệt kê màn hình macOS kết hợp `CGDisplayBounds` (Top-Left logical points)
/// và metadata `NSScreen` (`backingScaleFactor`, `localizedName`, `safeAreaInsets.top`, `visibleFrame`).
/// Không cache tĩnh danh sách màn hình để hỗ trợ hot-plug, clamshell và Sidecar/AirPlay.
type MacScreenEnumerator() =

    let toDetail (index: int) (raw: MacNative.NativeDisplayInfo) : MacDisplayDetail =
        let name =
            if String.IsNullOrWhiteSpace raw.Name then
                sprintf "Display %u" raw.DisplayId
            else
                raw.Name

        let scale =
            if raw.BackingScaleFactor > 0.0 then
                ScaleFactor.Create(raw.BackingScaleFactor)
            else
                ScaleFactor.OneHundred

        let bounds =
            {
              X = raw.X
              Y = raw.Y
              Width = raw.Width
              Height = raw.Height
            }

        let visibleBounds =
            if raw.VisibleWidth > 0.0 && raw.VisibleHeight > 0.0 then
                {
                  X = raw.VisibleX
                  Y = raw.VisibleY
                  Width = raw.VisibleWidth
                  Height = raw.VisibleHeight
                }
            else
                bounds

        let info =
            {
              Index = index
              Name = name
              IsPrimary = raw.IsPrimary
              VirtualBounds = bounds
              PhysicalBounds = ScreenInfo.ComputePhysicalBounds bounds scale
              ScaleFactor = scale
            }

        {
          Info = info
          DisplayId = raw.DisplayId
          SafeAreaInsetTop = raw.SafeAreaTop
          VisibleBounds = visibleBounds
        }

    /// Trả về danh sách màn hình chi tiết trực tiếp từ WindowServer (không cache tĩnh).
    member _.GetDisplayDetails() : MacDisplayDetail list =
        try
            MacNative.getDisplays ()
            |> List.mapi toDetail
        with _ ->
            []

    /// Lấy chiều cao logical points của màn hình chính (origin = (0, 0)).
    member this.TryGetPrimaryHeight() : float option =
        let details = this.GetDisplayDetails()
        match details |> List.tryFind (fun d -> d.Info.IsPrimary) with
        | Some primary -> Some primary.Info.VirtualBounds.Height
        | None ->
            match details with
            | first :: _ -> Some first.Info.VirtualBounds.Height
            | [] -> None

    interface IScreenEnumerator with
        member this.GetScreens() =
            this.GetDisplayDetails()
            |> List.map (fun d -> d.Info)

        member this.GetVirtualScreenBounds() =
            this.GetDisplayDetails()
            |> List.map (fun d -> d.Info)
            |> MacCoordinateConversion.computeVirtualBounds

        member this.TryGetScreenAtCursor() =
            try
                match MacNative.getCursorPosition () with
                | None -> None
                | Some(x, y) ->
                    let screens =
                        this.GetDisplayDetails()
                        |> List.map (fun d -> d.Info)

                    MacCoordinateConversion.findScreenContaining screens { X = x; Y = y }
            with _ ->
                None
