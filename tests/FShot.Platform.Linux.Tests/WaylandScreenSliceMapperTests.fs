module FShot.Platform.Linux.Tests.WaylandScreenSliceMapperTests

open FShot.Core.Geometry
open FShot.Platform.Abstractions.Screen
open FShot.Platform.Linux.Wayland
open Xunit

let private screen (index: int) (name: string) (primary: bool) (x: float) (y: float) (w: float) (h: float) (scale: float) =
    let vb = { X = x; Y = y; Width = w; Height = h }
    let sf = ScaleFactor.Create scale
    {
      Index = index
      Name = name
      IsPrimary = primary
      VirtualBounds = vb
      PhysicalBounds = ScreenInfo.ComputePhysicalBounds vb sf
      ScaleFactor = sf
    }

[<Fact>]
let ``computeTotalBounds trả về box rỗng khi không có màn hình`` () =
    let bounds = WaylandScreenSliceMapper.computeTotalBounds []
    Assert.Equal(0.0, bounds.Width)
    Assert.Equal(0.0, bounds.Height)

[<Fact>]
let ``computeTotalBounds bao phủ đúng mọi màn hình kể cả tọa độ âm`` () =
    let screens =
        [
          screen 0 "DP-1" true 0.0 0.0 1920.0 1080.0 1.0
          screen 1 "DP-2" false -640.0 0.0 640.0 480.0 1.0
        ]
    let bounds = WaylandScreenSliceMapper.computeTotalBounds screens
    Assert.Equal(-640.0, bounds.X)
    Assert.Equal(0.0, bounds.Y)
    Assert.Equal(2560.0, bounds.Width)
    Assert.Equal(1080.0, bounds.Height)

[<Fact>]
let ``sliceForScreen màn hình scale 1:1 ánh xạ đúng pixel`` () =
    let s = screen 0 "DP-1" true 0.0 0.0 1920.0 1080.0 1.0
    let total = { X = 0.0; Y = 0.0; Width = 1920.0; Height = 1080.0 }
    let slice = WaylandScreenSliceMapper.sliceForScreen total 1920 1080 s
    Assert.Equal(0, slice.SrcX)
    Assert.Equal(0, slice.SrcY)
    Assert.Equal(1920, slice.SrcWidth)
    Assert.Equal(1080, slice.SrcHeight)
    Assert.Equal(1.0, slice.ScaleFactor.Value)

[<Fact>]
let ``sliceForScreen màn hình thứ hai (mixed-DPI) tính đúng offset`` () =
    // Màn 1: 1920x1080 scale 1.0; Màn 2 (phải): 3840x2160 scale 1.5 → logical 2560x1440.
    let s = screen 1 "DP-2" false 1920.0 0.0 2560.0 1440.0 1.5
    // Ảnh Portal ghép: tổng physical 1920 + 3840 = 5760 rộng, cao 2160.
    let total = { X = 0.0; Y = 0.0; Width = 4480.0; Height = 1440.0 }
    let imgW = 5760
    let imgH = 2160
    let slice = WaylandScreenSliceMapper.sliceForScreen total imgW imgH s
    Assert.Equal(2469, slice.SrcX) // round(1920 * (5760/4480))
    Assert.Equal(0, slice.SrcY)
    Assert.Equal(3291, slice.SrcWidth) // round(2560 * (5760/4480))
    Assert.Equal(2160, slice.SrcHeight) // round(1440 * (2160/1440))
    // Scale thực tế = srcW / logicalWidth = 3291 / 2560 ≈ 1.2855.
    Assert.True(System.Math.Abs(slice.ScaleFactor.Value - 3291.0 / 2560.0) < 1e-9)
