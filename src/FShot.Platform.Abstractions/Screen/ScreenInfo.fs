namespace FShot.Platform.Abstractions.Screen

open System
open FShot.Core.Geometry

/// Thông tin về một màn hình trong hệ thống (đa nền tảng).
/// Xem tài liệu 01_02_CoreContracts.md, mục 1.
type ScreenInfo =
    {
      Index: int
      Name: string
      IsPrimary: bool
      /// Hệ tọa độ Logical (DIP / Points) dùng cho kích thước cửa sổ Avalonia và bố cục tương đối giữa các màn hình.
      VirtualBounds: Rect
      /// Hệ tọa độ Physical / Native của OS (rcMonitor trên Win32, XRRMonitorInfo trên X11,
      /// Screen.Bounds trên Wayland, round(VirtualBounds * scale) trên macOS).
      PhysicalBounds: Rect
      ScaleFactor: ScaleFactor
    }

    /// Tính `PhysicalBounds` chuẩn từ `VirtualBounds` và `ScaleFactor`.
    static member ComputePhysicalBounds (virtualBounds: Rect) (scaleFactor: ScaleFactor) : Rect =
        let s = scaleFactor.Value
        {
          X = Math.Round(virtualBounds.X * s)
          Y = Math.Round(virtualBounds.Y * s)
          Width = Math.Round(virtualBounds.Width * s)
          Height = Math.Round(virtualBounds.Height * s)
        }

    /// Tính kích thước physical pixel.
    /// Ưu tiên kích thước từ `PhysicalBounds` (đã hiệu chuẩn theo OS) nếu dương;
    /// ngược lại fallback về `round(virtualWidth * scale), round(virtualHeight * scale)`.
    member this.PhysicalSize =
        if this.PhysicalBounds.Width > 0.0 && this.PhysicalBounds.Height > 0.0 then
            (int (Math.Round(this.PhysicalBounds.Width)), int (Math.Round(this.PhysicalBounds.Height)))
        else
            let s = this.ScaleFactor.Value
            let width = int (Math.Round(this.VirtualBounds.Width * s))
            let height = int (Math.Round(this.VirtualBounds.Height * s))
            (width, height)

    /// Kiểm tra một điểm logical có nằm trong màn hình không.
    /// Công thức: x >= L && x < R && y >= T && y < B.
    member this.Contains(point: Point) =
        point.X >= this.VirtualBounds.Left
        && point.X < this.VirtualBounds.Right
        && point.Y >= this.VirtualBounds.Top
        && point.Y < this.VirtualBounds.Bottom

    /// Kiểm tra một điểm physical pixel có nằm trong `PhysicalBounds` của màn hình không.
    member this.ContainsPhysical(point: Point) =
        point.X >= this.PhysicalBounds.Left
        && point.X < this.PhysicalBounds.Right
        && point.Y >= this.PhysicalBounds.Top
        && point.Y < this.PhysicalBounds.Bottom
