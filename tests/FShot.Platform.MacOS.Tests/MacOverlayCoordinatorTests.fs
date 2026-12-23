namespace FShot.Platform.MacOS.Tests

open Xunit
open FShot.Core.Geometry
open FShot.Platform.Abstractions.Screen
open FShot.Platform.MacOS.Overlay
open FShot.Platform.MacOS.Screen

module MacOverlayCoordinatorTests =

    let private makeDetail index name isPrimary displayId x y w h scale notch =
        let bounds = { X = x; Y = y; Width = w; Height = h }
        {
          Info =
            {
              Index = index
              Name = name
              IsPrimary = isPrimary
              VirtualBounds = bounds
              PhysicalBounds = ScreenInfo.ComputePhysicalBounds bounds (ScaleFactor.Create scale)
              ScaleFactor = ScaleFactor.Create scale
            }
          DisplayId = displayId
          SafeAreaInsetTop = notch
          VisibleBounds = bounds
        }

    [<Fact>]
    let ``PerMonitorFullscreen creates one plan per display with cursor focus`` () =
        let main = makeDetail 0 "MacBook Retina" true 1u 0.0 0.0 1512.0 982.0 2.0 37.0
        let ext = makeDetail 1 "DELL U2723QE" false 2u 1512.0 -98.0 1920.0 1080.0 1.0 0.0

        let plans = MacOverlayPlanner.buildPlans true [ main; ext ] (Some(1800.0, 200.0))

        Assert.Equal(2, plans.Length)
        Assert.False(plans.[0].IsFocused)
        Assert.Equal(2.0, plans.[0].ScaleFactor.Value, 6)
        Assert.Equal(37.0, plans.[0].SafeAreaInsetTop, 6)

        Assert.True(plans.[1].IsFocused)
        Assert.Equal(1.0, plans.[1].ScaleFactor.Value, 6)
        Assert.Equal(0.0, plans.[1].BottomLeftFrame.Y, 6)

    [<Fact>]
    let ``PerMonitorFullscreen falls back to primary window focus when cursor is unavailable`` () =
        let ext = makeDetail 0 "External" false 2u -1920.0 0.0 1920.0 1080.0 1.0 0.0
        let main = makeDetail 1 "Built-in" true 1u 0.0 0.0 1512.0 982.0 2.0 37.0

        let plans = MacOverlayPlanner.buildPlans true [ ext; main ] None

        Assert.Equal(2, plans.Length)
        Assert.False(plans.[0].IsFocused)
        Assert.True(plans.[1].IsFocused)

    [<Fact>]
    let ``SingleVirtualDesktop creates a single merged plan when spans-displays is enabled`` () =
        let left = makeDetail 0 "Left" false 2u -1920.0 0.0 1920.0 1080.0 1.0 0.0
        let main = makeDetail 1 "Main" true 1u 0.0 0.0 1512.0 982.0 2.0 37.0

        let plans = MacOverlayPlanner.buildPlans false [ left; main ] (Some(10.0, 10.0))

        Assert.Single(plans) |> ignore
        let plan = plans.Head
        Assert.Equal(-1, plan.ScreenIndex)
        Assert.Equal(-1920.0, plan.LogicalBounds.X, 6)
        Assert.Equal(3432.0, plan.LogicalBounds.Width, 6)
        Assert.Equal(2.0, plan.ScaleFactor.Value, 6)
        Assert.True(plan.IsFocused)

    [<Fact>]
    let ``MacOverlaySession closes all registered windows exactly once`` () =
        let session = MacOverlaySession()
        let mutable countA = 0
        let mutable countB = 0

        session.RegisterCloseAction(fun () -> countA <- countA + 1)
        session.RegisterCloseAction(fun () -> countB <- countB + 1)

        Assert.False(session.IsClosed)
        session.CloseAll()
        session.CloseAll()

        Assert.True(session.IsClosed)
        Assert.Equal(1, countA)
        Assert.Equal(1, countB)
