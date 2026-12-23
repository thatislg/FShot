module FShot.Platform.Linux.Tests.WaylandScreenEnumeratorTests

open FShot.Core.Domain
open FShot.Core.Geometry
open FShot.Platform.Abstractions.Screen
open FShot.Platform.Linux.Wayland
open Xunit

type private FakeFallbackEnumerator(screens: ScreenInfo list, cursorIndexOpt: int option) =
    interface IScreenEnumerator with
        member _.GetScreens() = screens
        member _.GetVirtualScreenBounds() = WaylandScreenSliceMapper.computeTotalBounds screens
        member _.TryGetScreenAtCursor() =
            cursorIndexOpt |> Option.bind (fun idx -> screens |> List.tryFind (fun s -> s.Index = idx))

[<Fact>]
let ``WaylandScreenEnumerator quy đổi đúng tọa độ physical sang logical với fractional scaling`` () =
    let snaps =
        [
          {
            DisplayName = "eDP-1"
            BoundsX = 0
            BoundsY = 0
            BoundsWidth = 2880
            BoundsHeight = 1800
            Scaling = 1.5
            IsPrimary = true
          }
          {
            DisplayName = ""
            BoundsX = 2880
            BoundsY = 0
            BoundsWidth = 1920
            BoundsHeight = 1080
            Scaling = 1.0
            IsPrimary = false
          }
        ]

    let enumerator = WaylandScreenEnumerator((fun () -> snaps), None) :> IScreenEnumerator
    let screens = enumerator.GetScreens()

    Assert.Equal(2, screens.Length)
    Assert.Equal("eDP-1", screens[0].Name)
    Assert.Equal(1920.0, screens[0].VirtualBounds.Width)
    Assert.Equal(1200.0, screens[0].VirtualBounds.Height)
    Assert.Equal(1.5, screens[0].ScaleFactor.Value)

    Assert.Equal("Monitor 2", screens[1].Name)
    Assert.Equal(2880.0, screens[1].VirtualBounds.X)

    let total = enumerator.GetVirtualScreenBounds()
    Assert.Equal(0.0, total.X)
    Assert.Equal(4800.0, total.Width)
    Assert.Equal(1200.0, total.Height)

[<Fact>]
let ``WaylandScreenEnumerator tự động fallback khi Avalonia chưa khởi tạo (Headless CLI)`` () =
    let fbScreens =
        [
          let vb = { X = 0.0; Y = 0.0; Width = 2560.0; Height = 1440.0 }
          let sf = ScaleFactor.Create 1.25
          {
            Index = 0
            Name = "DP-1"
            IsPrimary = true
            VirtualBounds = vb
            PhysicalBounds = ScreenInfo.ComputePhysicalBounds vb sf
            ScaleFactor = sf
          }
        ]
    let fallback = FakeFallbackEnumerator(fbScreens, Some 0) :> IScreenEnumerator
    let enumerator = WaylandScreenEnumerator((fun () -> []), Some fallback) :> IScreenEnumerator

    let screens = enumerator.GetScreens()
    Assert.Single(screens) |> ignore
    Assert.Equal("DP-1", screens[0].Name)
    Assert.Equal(2560.0, enumerator.GetVirtualScreenBounds().Width)

[<Fact>]
let ``TryGetScreenAtCursor vẫn trả màn hình đầu tiên khi Wayland không đặt cờ IsPrimary`` () =
    let snaps =
        [
          {
            DisplayName = "HDMI-A-1"
            BoundsX = 0
            BoundsY = 0
            BoundsWidth = 1920
            BoundsHeight = 1080
            Scaling = 1.0
            IsPrimary = false
          }
        ]
    let enumerator = WaylandScreenEnumerator((fun () -> snaps), None) :> IScreenEnumerator
    match enumerator.TryGetScreenAtCursor() with
    | None -> Assert.Fail("Expected first screen fallback when IsPrimary is false")
    | Some s -> Assert.Equal("HDMI-A-1", s.Name)

[<Fact>]
let ``buildVirtualCaptureResult không báo SurfaceIsEmpty khi screens rỗng và tính đúng ScaleFactor HiDPI`` () =
    let px = Array.create (2880 * 1800 * 4) 0xFFuy

    // 1. Khi screens rỗng (pure Wayland headless): fallback về kích thước thật của ảnh Portal
    match WaylandPortalBitmap.buildVirtualCaptureResult [] px 2880 1800 with
    | Error err -> Assert.Fail(sprintf "Unexpected error: %A" err)
    | Ok res ->
        Assert.Equal(2880.0, res.VirtualBounds.Width)
        Assert.Equal(1800.0, res.VirtualBounds.Height)
        Assert.Equal(1.0, res.ScaleFactor.Value)

    // 2. Khi màn hình KDE Wayland đặt scale 150% (logical 1920x1200, physical 2880x1800): ScaleFactor phải là 1.5
    let hiDpiScreens =
        [
          let vb = { X = 0.0; Y = 0.0; Width = 1920.0; Height = 1200.0 }
          let sf = ScaleFactor.Create 1.5
          {
            Index = 0
            Name = "eDP-1"
            IsPrimary = true
            VirtualBounds = vb
            PhysicalBounds = ScreenInfo.ComputePhysicalBounds vb sf
            ScaleFactor = sf
          }
        ]
    match WaylandPortalBitmap.buildVirtualCaptureResult hiDpiScreens px 2880 1800 with
    | Error err -> Assert.Fail(sprintf "Unexpected error: %A" err)
    | Ok res ->
        Assert.Equal(1920.0, res.VirtualBounds.Width)
        Assert.Equal(1.5, res.ScaleFactor.Value)

[<Fact>]
let ``cropScreenCaptureResult cắt đúng pixel offset của màn hình thứ hai`` () =
    // Ảnh ghép rộng 4x2 pixels: nửa trái (2x2) màu xanh dương (B=255), nửa phải (2x2) màu đỏ (R=255).
    let fullW, fullH = 4, 2
    let fullPx = Array.zeroCreate<byte> (fullW * fullH * 4)
    for y = 0 to fullH - 1 do
        for x = 0 to fullW - 1 do
            let idx = (y * fullW + x) * 4
            if x < 2 then
                fullPx[idx] <- 255uy     // Blue
                fullPx[idx + 3] <- 255uy
            else
                fullPx[idx + 2] <- 255uy // Red
                fullPx[idx + 3] <- 255uy

    let screens =
        [
          { Index = 0; Name = "DP-1"; IsPrimary = true; VirtualBounds = { X = 0.0; Y = 0.0; Width = 2.0; Height = 2.0 }; PhysicalBounds = { X = 0.0; Y = 0.0; Width = 2.0; Height = 2.0 }; ScaleFactor = ScaleFactor.Create 1.0 }
          { Index = 1; Name = "DP-2"; IsPrimary = false; VirtualBounds = { X = 2.0; Y = 0.0; Width = 2.0; Height = 2.0 }; PhysicalBounds = { X = 2.0; Y = 0.0; Width = 2.0; Height = 2.0 }; ScaleFactor = ScaleFactor.Create 1.0 }
        ]
    let fullRes =
        {
          Pixels = fullPx
          Width = fullW
          Height = fullH
          Stride = fullW * 4
          PixelFormat = PixelFormat.Bgra32
          VirtualBounds = { X = 0.0; Y = 0.0; Width = 4.0; Height = 2.0 }
          ScaleFactor = ScaleFactor.Create 1.0
          ScreenIndex = 0
        }

    match WaylandPortalBitmap.cropScreenCaptureResult fullRes screens 1 with
    | Error err -> Assert.Fail(sprintf "Unexpected error: %A" err)
    | Ok cropped ->
        Assert.Equal(2, cropped.Width)
        Assert.Equal(2, cropped.Height)
        Assert.Equal(8, cropped.Stride)
        Assert.Equal(16, cropped.Pixels.Length)
        // Pixel đầu tiên của màn hình 1 phải là màu đỏ (B=0, G=0, R=255, A=255), không phải màu xanh của màn hình 0!
        Assert.Equal(0uy, cropped.Pixels[0])
        Assert.Equal(255uy, cropped.Pixels[2])
