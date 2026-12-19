namespace FShot.Platform.Linux.Wayland

open System
open FShot.Core.Geometry
open FShot.Platform.Abstractions.Screen

/// Vùng cắt (slice) trên ảnh ghép Portal tương ứng với một màn hình.
/// Tọa độ tính theo pixel physical của ảnh Portal (KHÔNG phải logical).
type WaylandSlice =
    {
      SrcX: int
      SrcY: int
      SrcWidth: int
      SrcHeight: int
      /// Hệ số scale thực tế = srcW / logicalWidth. Nhờ đó `CaptureResult.LogicalSelectionToPhysical`
      /// luôn crop đúng pixel 1:1 dù compositor ghép ảnh theo quy ước physical hay logical-scaled.
      ScaleFactor: ScaleFactor
    }

/// Thuật toán ánh xạ giữa ảnh ghép Portal và tọa độ màn hình Avalonia (mixed-DPI / fractional scaling).
/// Thuần (pure) — không I/O, unit-test được.
/// Xem tài liệu 06_02_WaylandCaptureAndScreenMapping.md, mục 2.2.
module WaylandScreenSliceMapper =

    /// Bounding box bao toàn bộ VirtualBounds của danh sách màn hình (hỗ trợ tọa độ âm X/Y).
    let computeTotalBounds (screens: ScreenInfo list) : Rect =
        if List.isEmpty screens then
            { X = 0.0; Y = 0.0; Width = 0.0; Height = 0.0 }
        else
            let left = screens |> List.minBy (fun s -> s.VirtualBounds.Left) |> fun s -> s.VirtualBounds.Left
            let top = screens |> List.minBy (fun s -> s.VirtualBounds.Top) |> fun s -> s.VirtualBounds.Top
            let right = screens |> List.maxBy (fun s -> s.VirtualBounds.Right) |> fun s -> s.VirtualBounds.Right
            let bottom = screens |> List.maxBy (fun s -> s.VirtualBounds.Bottom) |> fun s -> s.VirtualBounds.Bottom
            {
              X = left
              Y = top
              Width = right - left
              Height = bottom - top
            }

    /// Tính vùng cắt + scale factor cho một màn hình dựa trên kích thước ảnh Portal và bounding box tổng.
    let sliceForScreen (totalBounds: Rect) (imgW: int) (imgH: int) (screen: ScreenInfo) : WaylandSlice =
        let ratioX = float imgW / totalBounds.Width
        let ratioY = float imgH / totalBounds.Height
        let srcX = int (Math.Round((screen.VirtualBounds.X - totalBounds.X) * ratioX))
        let srcY = int (Math.Round((screen.VirtualBounds.Y - totalBounds.Y) * ratioY))
        let srcW = int (Math.Round(screen.VirtualBounds.Width * ratioX))
        let srcH = int (Math.Round(screen.VirtualBounds.Height * ratioY))
        let logicalW = max 1.0 screen.VirtualBounds.Width
        {
          SrcX = srcX
          SrcY = srcY
          SrcWidth = max 1 srcW
          SrcHeight = max 1 srcH
          ScaleFactor = ScaleFactor.Create(float srcW / logicalW)
        }
