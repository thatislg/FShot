namespace FShot.Platform.MacOS.Tests

open System
open Xunit
open FShot.Core.Geometry
open FShot.Platform.Abstractions.Screen
open FShot.Platform.MacOS.Screen

module MacScreenEnumeratorTests =

    let private makeScreen index name isPrimary x y w h scale =
        let bounds =
            {
              X = x
              Y = y
              Width = w
              Height = h
            }
        let scaleFactor = ScaleFactor.Create scale
        {
          Index = index
          Name = name
          IsPrimary = isPrimary
          VirtualBounds = bounds
          PhysicalBounds = ScreenInfo.ComputePhysicalBounds bounds scaleFactor
          ScaleFactor = scaleFactor
        }

    [<Fact>]
    let ``topLeftToBottomLeftY converts primary screen to origin Y zero`` () =
        let primaryHeight = 982.0
        let yBottomLeft = MacCoordinateConversion.topLeftToBottomLeftY primaryHeight 0.0 982.0
        Assert.Equal(0.0, yBottomLeft, 6)

    [<Fact>]
    let ``topLeftToBottomLeftY uses primaryHeight for secondary screen with different height`` () =
        // Màn chính cao 982, màn phụ cao 1080 đặt lệch lên trên (Y_cg = -98)
        let primaryHeight = 982.0
        let yBottomLeft = MacCoordinateConversion.topLeftToBottomLeftY primaryHeight -98.0 1080.0
        // 982 - (-98 + 1080) = 0
        Assert.Equal(0.0, yBottomLeft, 6)

    [<Fact>]
    let ``rect conversion round trips accurately with negative coordinates`` () =
        let primaryHeight = 982.0
        let original =
            {
              X = -1920.0
              Y = -200.0
              Width = 1920.0
              Height = 1080.0
            }

        let bottomLeft = MacCoordinateConversion.rectTopLeftToBottomLeft primaryHeight original
        Assert.Equal(-1920.0, bottomLeft.X, 6)
        Assert.Equal(102.0, bottomLeft.Y, 6)
        Assert.Equal(1920.0, bottomLeft.Width, 6)
        Assert.Equal(1080.0, bottomLeft.Height, 6)

        let backToTopLeft = MacCoordinateConversion.rectBottomLeftToTopLeft primaryHeight bottomLeft
        Assert.Equal(original.X, backToTopLeft.X, 6)
        Assert.Equal(original.Y, backToTopLeft.Y, 6)
        Assert.Equal(original.Width, backToTopLeft.Width, 6)
        Assert.Equal(original.Height, backToTopLeft.Height, 6)

    [<Fact>]
    let ``computeVirtualBounds handles empty screen list`` () =
        let bounds = MacCoordinateConversion.computeVirtualBounds []
        Assert.Equal(0.0, bounds.X, 6)
        Assert.Equal(0.0, bounds.Y, 6)
        Assert.Equal(0.0, bounds.Width, 6)
        Assert.Equal(0.0, bounds.Height, 6)

    [<Fact>]
    let ``computeVirtualBounds handles mixed-DPI and negative coordinates`` () =
        let left = makeScreen 0 "Left" false -1920.0 -100.0 1920.0 1080.0 1.0
        let main = makeScreen 1 "Built-in Retina Display" true 0.0 0.0 1512.0 982.0 2.0
        let bounds = MacCoordinateConversion.computeVirtualBounds [ left; main ]

        Assert.Equal(-1920.0, bounds.X, 6)
        Assert.Equal(-100.0, bounds.Y, 6)
        Assert.Equal(3432.0, bounds.Width, 6)
        Assert.Equal(1082.0, bounds.Height, 6)
        Assert.Equal((3024, 1964), main.PhysicalSize)
        Assert.Equal((1920, 1080), left.PhysicalSize)

    [<Fact>]
    let ``findScreenContaining matches half-open bounds accurately`` () =
        let left = makeScreen 0 "Left" false -1920.0 0.0 1920.0 1080.0 1.0
        let main = makeScreen 1 "Main" true 0.0 0.0 1512.0 982.0 2.0
        let screens = [ left; main ]

        let atBoundary = MacCoordinateConversion.findScreenContaining screens { X = 0.0; Y = 0.0 }
        Assert.True(atBoundary.IsSome)
        Assert.Equal("Main", atBoundary.Value.Name)

        let onLeft = MacCoordinateConversion.findScreenContaining screens { X = -1.0; Y = 500.0 }
        Assert.True(onLeft.IsSome)
        Assert.Equal("Left", onLeft.Value.Name)

        let outside = MacCoordinateConversion.findScreenContaining screens { X = 2000.0; Y = 500.0 }
        Assert.True(outside.IsNone)

    [<Fact>]
    let ``MacScreenEnumerator queries live macOS displays without throwing`` () =
        let enumerator = MacScreenEnumerator()
        let details = enumerator.GetDisplayDetails()
        let screens = (enumerator :> IScreenEnumerator).GetScreens()
        let virtualBounds = (enumerator :> IScreenEnumerator).GetVirtualScreenBounds()

        Assert.Equal(details.Length, screens.Length)
        Assert.True(virtualBounds.Width >= 0.0)
        Assert.True(virtualBounds.Height >= 0.0)

        for d in details do
            Assert.True(d.DisplayId <> 0u)
            Assert.True(d.Info.ScaleFactor.Value > 0.0)
            Assert.True(d.SafeAreaInsetTop >= 0.0)
            Assert.False(String.IsNullOrWhiteSpace d.Info.Name)
            let expectedPhys = ScreenInfo.ComputePhysicalBounds d.Info.VirtualBounds d.Info.ScaleFactor
            Assert.Equal(expectedPhys.X, d.Info.PhysicalBounds.X, 6)
            Assert.Equal(expectedPhys.Y, d.Info.PhysicalBounds.Y, 6)
            Assert.Equal(expectedPhys.Width, d.Info.PhysicalBounds.Width, 6)
            Assert.Equal(expectedPhys.Height, d.Info.PhysicalBounds.Height, 6)

    [<Fact>]
    let ``PhysicalBounds computes round(VirtualBounds * scale) accurately for negative and Retina displays`` () =
        let retina = makeScreen 0 "Built-in Retina Display" true 0.0 0.0 1512.0 982.0 2.0
        Assert.Equal(0.0, retina.PhysicalBounds.X, 6)
        Assert.Equal(0.0, retina.PhysicalBounds.Y, 6)
        Assert.Equal(3024.0, retina.PhysicalBounds.Width, 6)
        Assert.Equal(1964.0, retina.PhysicalBounds.Height, 6)

        let extNeg = makeScreen 1 "External" false -1920.0 -240.0 1920.0 1080.0 1.25
        Assert.Equal(-2400.0, extNeg.PhysicalBounds.X, 6)
        Assert.Equal(-300.0, extNeg.PhysicalBounds.Y, 6)
        Assert.Equal(2400.0, extNeg.PhysicalBounds.Width, 6)
        Assert.Equal(1350.0, extNeg.PhysicalBounds.Height, 6)
        Assert.Equal((2400, 1350), extNeg.PhysicalSize)
        Assert.True(extNeg.ContainsPhysical({ X = -2400.0; Y = -300.0 }))
        Assert.False(extNeg.ContainsPhysical({ X = 0.0; Y = 0.0 }))

    [<Fact>]
    let ``MacScreenEnumerator TryGetScreenAtCursor does not throw`` () =
        let enumerator = MacScreenEnumerator() :> IScreenEnumerator
        let result = enumerator.TryGetScreenAtCursor()
        match result with
        | Some s -> Assert.True(s.VirtualBounds.Width > 0.0 && s.VirtualBounds.Height > 0.0)
        | None -> ()
