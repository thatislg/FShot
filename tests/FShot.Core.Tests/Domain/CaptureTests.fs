module FShot.Core.Tests.Domain.CaptureTests

open System
open FShot.Core.Geometry
open FShot.Core.Domain
open Xunit

/// Kiểm tra tạo CaptureRequest mặc định.
[<Fact>]
let ``CaptureRequest mặc định có đúng giá trị`` () =
    let request = CaptureRequest.Default
    Assert.Equal(CaptureMode.GuiInteractive, request.Mode)
    Assert.Equal(0, request.DelayMs)
    Assert.True(request.InitialSelection.IsNone)
    Assert.False(request.AcceptOnSelect)
    Assert.Equal(OutputTarget.OpenGui, request.OutputTarget)

/// Kiểm tra tính thời điểm chụp.
/// Công thức: captureTime = requestTime + DelayMs.
[<Fact>]
let ``CaptureTime được tính đúng`` () =
    let request = { CaptureRequest.Default with DelayMs = 1500 }
    let requestTime = DateTime.UtcNow
    let captureTime = request.CaptureTime(requestTime)
    let expected = requestTime.AddMilliseconds(1500.0)
    Assert.Equal(expected, captureTime)

/// Kiểm tra DelayMs = 0 không làm dịch chuyển thời điểm chụp.
[<Fact>]
let ``CaptureTime với delay 0 giữ nguyên requestTime`` () =
    let request = { CaptureRequest.Default with DelayMs = 0 }
    let requestTime = DateTime.UtcNow
    let captureTime = request.CaptureTime(requestTime)
    Assert.Equal(requestTime, captureTime)

/// Kiểm tra CaptureResult tính đúng tổng số byte.
/// Công thức: totalBytes = Stride * Height.
[<Fact>]
let ``CaptureResult tính tổng số byte đúng`` () =
    let result =
        {
          Pixels = Array.zeroCreate (11520 * 1620)
          Width = 2880
          Height = 1620
          Stride = 11520
          PixelFormat = PixelFormat.Bgra32
          VirtualBounds =
            {
              X = 0.0
              Y = 0.0
              Width = 1920.0
              Height = 1080.0
            }
          ScaleFactor = ScaleFactor.Create 1.5
          ScreenIndex = 0
        }
    Assert.Equal(4, result.BytesPerPixel)
    Assert.Equal(11520 * 1620, result.TotalBytes)

/// Kiểm tra chuyển vùng chọn logical sang physical.
/// Công thức: round((virtual - VirtualBounds) * scaleFactor).
[<Fact>]
let ``LogicalSelectionToPhysical đúng với scale 1.5`` () =
    let result =
        {
          Pixels = Array.empty
          Width = 2880
          Height = 1620
          Stride = 11520
          PixelFormat = PixelFormat.Bgra32
          VirtualBounds =
            {
              X = 0.0
              Y = 0.0
              Width = 1920.0
              Height = 1080.0
            }
          ScaleFactor = ScaleFactor.Create 1.5
          ScreenIndex = 0
        }
    let selection =
        {
          X = 100.0
          Y = 80.0
          Width = 300.0
          Height = 200.0
        }
    let physical = result.LogicalSelectionToPhysical selection
    Assert.Equal(150.0, physical.X)
    Assert.Equal(120.0, physical.Y)
    Assert.Equal(450.0, physical.Width)
    Assert.Equal(300.0, physical.Height)

/// Kiểm tra LogicalSelectionToPhysical trừ VirtualBounds khi bitmap không bắt đầu tại (0,0).
[<Fact>]
let ``LogicalSelectionToPhysical trừ VirtualBounds cho màn hình phụ`` () =
    let result =
        {
          Pixels = Array.empty
          Width = 1920
          Height = 1080
          Stride = 7680
          PixelFormat = PixelFormat.Bgra32
          VirtualBounds =
            {
              X = 1920.0
              Y = 0.0
              Width = 1920.0
              Height = 1080.0
            }
          ScaleFactor = ScaleFactor.Create 1.0
          ScreenIndex = 1
        }
    let selection =
        {
          X = 2000.0
          Y = 100.0
          Width = 300.0
          Height = 200.0
        }
    let physical = result.LogicalSelectionToPhysical selection
    Assert.Equal(80.0, physical.X)
    Assert.Equal(100.0, physical.Y)
    Assert.Equal(300.0, physical.Width)
    Assert.Equal(200.0, physical.Height)

/// Kiểm tra LogicalSelectionToPhysical với màn hình phụ có tọa độ âm Y và fractional scale.
[<Theory>]
[<InlineData(1.25)>]
[<InlineData(1.5)>]
[<InlineData(1.75)>]
[<InlineData(2.0)>]
let ``LogicalSelectionToPhysical đúng với màn hình phụ âm Y và fractional scale`` (scale: float) =
    let virtW = 1920.0
    let virtH = 1080.0
    let bmpW = int (Math.Round(virtW * scale))
    let bmpH = int (Math.Round(virtH * scale))
    let result =
        {
          Pixels = Array.empty
          Width = bmpW
          Height = bmpH
          Stride = bmpW * 4
          PixelFormat = PixelFormat.Bgra32
          VirtualBounds =
            {
              X = 1920.0
              Y = -240.0
              Width = virtW
              Height = virtH
            }
          ScaleFactor = ScaleFactor.Create scale
          ScreenIndex = 1
        }
    let selection =
        {
          X = 2020.0
          Y = -140.0
          Width = 400.0
          Height = 200.0
        }
    let physical = result.LogicalSelectionToPhysical selection
    Assert.Equal(Math.Round(100.0 * scale), physical.X)
    Assert.Equal(Math.Round(100.0 * scale), physical.Y)
    Assert.Equal(Math.Round(500.0 * scale) - Math.Round(100.0 * scale), physical.Width)
    Assert.Equal(Math.Round(300.0 * scale) - Math.Round(100.0 * scale), physical.Height)

/// Kiểm tra LogicalSelectionToPhysical tự suy (sx, sy) khi độ phân giải bitmap bất đối xứng so với VirtualBounds.
[<Fact>]
let ``LogicalSelectionToPhysical đúng với độ phân giải custom bất đối xứng 2560x1440 trên 1680x1050`` () =
    let result =
        {
          Pixels = Array.empty
          Width = 2560
          Height = 1440
          Stride = 2560 * 4
          PixelFormat = PixelFormat.Bgra32
          VirtualBounds =
            {
              X = 0.0
              Y = 0.0
              Width = 1680.0
              Height = 1050.0
            }
          // ScaleFactor danh nghĩa cố tình khác tỷ lệ thực (2560/1680 != 1440/1050 != 2.0)
          ScaleFactor = ScaleFactor.Create 2.0
          ScreenIndex = 1
        }
    let selection =
        {
          X = 420.0
          Y = 262.5
          Width = 840.0
          Height = 525.0
        }
    let physical = result.LogicalSelectionToPhysical selection
    Assert.Equal(640.0, physical.X)
    Assert.Equal(360.0, physical.Y)
    Assert.Equal(1280.0, physical.Width)
    Assert.Equal(720.0, physical.Height)

/// Kiểm tra LogicalSelectionToPhysical fallback sang ScaleFactor khi kích thước bitmap bằng 0.
[<Fact>]
let ``LogicalSelectionToPhysical fallback ScaleFactor khi Width hoặc Height bằng 0`` () =
    let result =
        {
          Pixels = Array.empty
          Width = 0
          Height = 0
          Stride = 0
          PixelFormat = PixelFormat.Bgra32
          VirtualBounds =
            {
              X = 100.0
              Y = 50.0
              Width = 1920.0
              Height = 1080.0
            }
          ScaleFactor = ScaleFactor.Create 1.5
          ScreenIndex = 0
        }
    let selection =
        {
          X = 200.0
          Y = 150.0
          Width = 200.0
          Height = 100.0
        }
    let physical = result.LogicalSelectionToPhysical selection
    Assert.Equal(150.0, physical.X)
    Assert.Equal(150.0, physical.Y)
    Assert.Equal(300.0, physical.Width)
    Assert.Equal(150.0, physical.Height)
