namespace FShot.Platform.MacOS.Tests

open Xunit
open FShot.Core.Geometry
open FShot.Platform.Abstractions.Screen
open FShot.Platform.MacOS.Overlay
open FShot.Platform.MacOS.Screen

module MacNotchLayoutHelperTests =

    let private makeDetail notchTop =
        let bounds = { X = 0.0; Y = 0.0; Width = 1512.0; Height = 982.0 }
        {
          Info =
            {
              Index = 0
              Name = "Built-in Retina Display"
              IsPrimary = true
              VirtualBounds = bounds
              PhysicalBounds = ScreenInfo.ComputePhysicalBounds bounds (ScaleFactor.Create 2.0)
              ScaleFactor = ScaleFactor.Create 2.0
            }
          DisplayId = 1u
          SafeAreaInsetTop = notchTop
          VisibleBounds = bounds
        }

    [<Fact>]
    let ``getSafeOverlayContentBounds insets top by notch height while keeping width intact`` () =
        let detail = makeDetail 37.0
        let safe = MacNotchLayoutHelper.getSafeOverlayContentBounds detail

        Assert.Equal(0.0, safe.X, 6)
        Assert.Equal(37.0, safe.Y, 6)
        Assert.Equal(1512.0, safe.Width, 6)
        Assert.Equal(945.0, safe.Height, 6)

    [<Fact>]
    let ``clampFloatingUiTop pushes toolbar below notch when selection touches top edge`` () =
        Assert.Equal(37.0, MacNotchLayoutHelper.clampFloatingUiTop 0.0 37.0 0.0, 6)
        Assert.Equal(37.0, MacNotchLayoutHelper.clampFloatingUiTop 0.0 37.0 12.0, 6)
        Assert.Equal(120.0, MacNotchLayoutHelper.clampFloatingUiTop 0.0 37.0 120.0, 6)

    [<Fact>]
    let ``clampFloatingUiRect keeps toolbar inside screen bounds and below notch`` () =
        let screen = { X = 0.0; Y = 0.0; Width = 1512.0; Height = 982.0 }
        let toolbarNearTop = { X = 1400.0; Y = 5.0; Width = 300.0; Height = 44.0 }
        let clamped = MacNotchLayoutHelper.clampFloatingUiRect screen 37.0 toolbarNearTop

        Assert.Equal(1212.0, clamped.X, 6)
        Assert.Equal(37.0, clamped.Y, 6)
        Assert.Equal(300.0, clamped.Width, 6)
        Assert.Equal(44.0, clamped.Height, 6)

    [<Fact>]
    let ``negative notch value is safely treated as zero`` () =
        let detail = makeDetail -10.0
        Assert.Equal(0.0, MacNotchLayoutHelper.getSafeAreaTop detail, 6)
        Assert.Equal(0.0, MacNotchLayoutHelper.clampFloatingUiTop 0.0 -10.0 0.0, 6)
