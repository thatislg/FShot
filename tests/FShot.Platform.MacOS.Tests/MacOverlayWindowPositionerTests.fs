namespace FShot.Platform.MacOS.Tests

open Xunit
open FShot.Core.Geometry
open FShot.Platform.Abstractions.Platform
open FShot.Platform.MacOS.Overlay
open FShot.Platform.MacOS.Screen

module MacOverlayWindowPositionerTests =

    [<Fact>]
    let ``isSupportedHandleDescriptor accepts NSWindow and NSView only`` () =
        Assert.True(MacOverlayWindowHelpers.isSupportedHandleDescriptor "NSWindow")
        Assert.True(MacOverlayWindowHelpers.isSupportedHandleDescriptor "nsview")
        Assert.False(MacOverlayWindowHelpers.isSupportedHandleDescriptor "HWND")
        Assert.False(MacOverlayWindowHelpers.isSupportedHandleDescriptor "XID")
        Assert.False(MacOverlayWindowHelpers.isSupportedHandleDescriptor "")

    [<Fact>]
    let ``computeOverlayFrame converts Top-Left bounds to Bottom-Left using primaryHeight`` () =
        let primaryHeight = 982.0
        let topLeft =
            {
              X = 1512.0
              Y = -98.0
              Width = 1920.0
              Height = 1080.0
            }

        let bottomLeft = MacOverlayWindowHelpers.computeOverlayFrame primaryHeight topLeft
        Assert.Equal(1512.0, bottomLeft.X, 6)
        Assert.Equal(0.0, bottomLeft.Y, 6)
        Assert.Equal(1920.0, bottomLeft.Width, 6)
        Assert.Equal(1080.0, bottomLeft.Height, 6)

    [<Fact>]
    let ``shouldMakeKey focuses only window containing cursor`` () =
        let leftScreen = { X = -1920.0; Y = 0.0; Width = 1920.0; Height = 1080.0 }
        let mainScreen = { X = 0.0; Y = 0.0; Width = 1512.0; Height = 982.0 }
        let cursorOnMain = Some(100.0, 200.0)

        Assert.False(MacOverlayWindowHelpers.shouldMakeKey cursorOnMain leftScreen)
        Assert.True(MacOverlayWindowHelpers.shouldMakeKey cursorOnMain mainScreen)
        Assert.True(MacOverlayWindowHelpers.shouldMakeKey None leftScreen)

    [<Fact>]
    let ``ApplyVirtualBounds ignores zero handle and unsupported descriptors`` () =
        let mutable called = false
        let screens = MacScreenEnumerator()
        let pos =
            MacOverlayWindowPositioner(
                screens,
                applyNative = (fun _ _ _ _ _ _ -> called <- true; true)
            ) :> IOverlayWindowPositioner

        let bounds = { X = 0.0; Y = 0.0; Width = 1920.0; Height = 1080.0 }
        pos.ApplyVirtualBounds(0n, "NSWindow", bounds, bounds)
        Assert.False(called)

        pos.ApplyVirtualBounds(12345n, "HWND", bounds, bounds)
        Assert.False(called)

    [<Fact>]
    let ``ApplyVirtualBounds invokes native shim with Bottom-Left coordinates and focus flag`` () =
        let mutable captured = None
        let screens = MacScreenEnumerator()
        let pos =
            MacOverlayWindowPositioner(
                screens,
                applyNative = (fun h x y w ht mk ->
                    captured <- Some(h, x, y, w, ht, mk)
                    true),
                getCursorPosition = (fun () -> Some(50.0, 50.0))
            ) :> IOverlayWindowPositioner

        let bounds = { X = 0.0; Y = 0.0; Width = 1512.0; Height = 982.0 }
        pos.ApplyVirtualBounds(42n, "NSWindow", bounds, bounds)

        match captured with
        | None -> Assert.Fail("Expected native apply callback to be invoked.")
        | Some(h, x, y, w, ht, mk) ->
            Assert.Equal(42n, h)
            Assert.Equal(0.0, x, 6)
            Assert.Equal(1512.0, w, 6)
            Assert.Equal(982.0, ht, 6)
            Assert.True(mk)
            Assert.True(System.Double.IsFinite y)

    [<Fact>]
    let ``ApplyVirtualBounds sets makeKey true for target secondary screen even when cursor is elsewhere`` () =
        let mutable captured = None
        let screens = MacScreenEnumerator()
        let pos =
            MacOverlayWindowPositioner(
                screens,
                applyNative = (fun h x y w ht mk ->
                    captured <- Some(h, x, y, w, ht, mk)
                    true),
                getCursorPosition = (fun () -> Some(50.0, 50.0))
            ) :> IOverlayWindowPositioner

        // Màn hình phụ bên phải (tọa độ âm Y), trong khi con trỏ chuột đang ở màn hình chính (50, 50)
        let secondaryBounds = { X = 1512.0; Y = -98.0; Width = 1920.0; Height = 1080.0 }
        pos.ApplyVirtualBounds(99n, "NSWindow", secondaryBounds, secondaryBounds)

        match captured with
        | None -> Assert.Fail("Expected native apply callback to be invoked.")
        | Some(h, x, _y, w, ht, mk) ->
            Assert.Equal(99n, h)
            Assert.Equal(1512.0, x, 6)
            Assert.Equal(1920.0, w, 6)
            Assert.Equal(1080.0, ht, 6)
            Assert.True(mk)
