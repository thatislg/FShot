module FShot.Platform.Linux.Tests.WaylandMultiMonitorCoordinatorTests

open FShot.Core.Domain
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

let private composite (w: int) (h: int) =
    {
      Pixels = Array.zeroCreate<byte> (w * h * 4)
      Width = w
      Height = h
      Stride = w * 4
      PixelFormat = FShot.Core.Domain.PixelFormat.Bgra32
      VirtualBounds = { X = 0.0; Y = 0.0; Width = float w; Height = float h }
      ScaleFactor = ScaleFactor.Create 1.0
      ScreenIndex = 0
    }

[<Fact>]
let ``startSession tạo N surface Idle và chưa có ActiveSurface`` () =
    let session = WaylandMultiMonitorCoordinator.startSession [ 0; 1; 2 ]
    Assert.Equal(3, session.Surfaces.Count)
    Assert.Equal(Idle, session.Surfaces[0])
    Assert.Equal(Idle, session.Surfaces[1])
    Assert.Equal(Idle, session.Surfaces[2])
    Assert.Equal(None, session.ActiveSurface)

[<Fact>]
let ``pointerPressed đặt màn hình k thành ActiveSurface và các màn khác về Idle`` () =
    let session = WaylandMultiMonitorCoordinator.startSession [ 0; 1 ]
    match WaylandMultiMonitorCoordinator.pointerPressed 1 session with
    | Continue s ->
        Assert.Equal(Some 1, s.ActiveSurface)
        Assert.Equal(Selecting, s.Surfaces[1])
        Assert.Equal(Idle, s.Surfaces[0])
    | Completed -> Assert.Fail("Expected Continue")

[<Fact>]
let ``pointerPressed chuyển ActiveSurface từ màn hình này sang màn hình khác`` () =
    let session = WaylandMultiMonitorCoordinator.startSession [ 0; 1 ]
    match WaylandMultiMonitorCoordinator.pointerPressed 0 session with
    | Continue s1 ->
        match WaylandMultiMonitorCoordinator.pointerPressed 1 s1 with
        | Continue s2 ->
            Assert.Equal(Some 1, s2.ActiveSurface)
            Assert.Equal(Selecting, s2.Surfaces[1])
            Assert.Equal(Idle, s2.Surfaces[0])
        | Completed -> Assert.Fail("Expected Continue")
    | Completed -> Assert.Fail("Expected Continue")

[<Fact>]
let ``commitSelection chỉ chốt khi k là màn hình active`` () =
    let session = WaylandMultiMonitorCoordinator.startSession [ 0 ]
    match WaylandMultiMonitorCoordinator.pointerPressed 0 session with
    | Continue s1 ->
        match WaylandMultiMonitorCoordinator.commitSelection 0 s1 with
        | Continue s2 -> Assert.Equal(Selected, s2.Surfaces[0])
        | Completed -> Assert.Fail("Expected Continue")
    | Completed -> Assert.Fail("Expected Continue")

[<Fact>]
let ``complete kết thúc phiên để đóng đồng loạt N cửa sổ`` () =
    let session = WaylandMultiMonitorCoordinator.startSession [ 0; 1 ]
    match WaylandMultiMonitorCoordinator.complete session with
    | Completed -> ()
    | Continue _ -> Assert.Fail("Expected Completed")

[<Fact>]
let ``sliceComposite cắt N slice với VirtualBounds là mỗi màn hình`` () =
    let screens =
        [
          screen 0 "DP-1" true 0.0 0.0 1920.0 1080.0 1.0
          screen 1 "DP-2" false 1920.0 0.0 1920.0 1080.0 1.0
        ]
    let comp = composite 3840 1080
    let slices = WaylandMultiMonitorCoordinator.sliceComposite comp screens
    Assert.Equal(2, slices.Length)
    Assert.Equal(0, slices[0].Screen.Index)
    Assert.Equal(1920, slices[0].Capture.Width)
    Assert.Equal(0.0, slices[0].Capture.VirtualBounds.X)
    Assert.Equal(1, slices[1].Screen.Index)
    Assert.Equal(1920, slices[1].Capture.Width)
    Assert.Equal(1920.0, slices[1].Capture.VirtualBounds.X)
