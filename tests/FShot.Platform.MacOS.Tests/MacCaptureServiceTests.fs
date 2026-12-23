namespace FShot.Platform.MacOS.Tests

open Xunit
open FShot.Core.Domain
open FShot.Core.Geometry
open FShot.Platform.Abstractions.Screen
open FShot.Platform.MacOS
open FShot.Platform.MacOS.Capture
open FShot.Platform.MacOS.Screen

module MacCaptureServiceTests =

    let private sampleDetail =
        let bounds =
            {
              X = 0.0
              Y = 0.0
              Width = 4.0
              Height = 2.0
            }
        {
          Info =
            {
              Index = 0
              Name = "Test Display"
              IsPrimary = true
              VirtualBounds = bounds
              PhysicalBounds = ScreenInfo.ComputePhysicalBounds bounds (ScaleFactor.Create 1.0)
              ScaleFactor = ScaleFactor.Create 1.0
            }
          DisplayId = 1u
          SafeAreaInsetTop = 0.0
          VisibleBounds = bounds
        }

    [<Fact>]
    let ``CaptureScreenAsync returns CaptureApiNotAvailable when headless`` () =
        let screens = MacScreenEnumerator()
        let service =
            MacCaptureService(
                screens,
                hasScreenRecordingPermission = (fun () -> true),
                hasGuiSession = (fun () -> false)
            ) :> ICaptureService

        let result = service.CaptureScreenAsync(0) |> Async.RunSynchronously
        Assert.Equal(Error CaptureError.CaptureApiNotAvailable, result)

    [<Fact>]
    let ``CaptureScreenAsync returns PermissionDenied when TCC access is missing`` () =
        let screens = MacScreenEnumerator()
        let service =
            MacCaptureService(
                screens,
                hasScreenRecordingPermission = (fun () -> false),
                hasGuiSession = (fun () -> true)
            ) :> ICaptureService

        let result = service.CaptureScreenAsync(0) |> Async.RunSynchronously
        Assert.Equal(Error CaptureError.PermissionDenied, result)

    [<Fact>]
    let ``CaptureScreenAsync returns ScreenNotFound for invalid screen index`` () =
        let screens = MacScreenEnumerator()
        let service =
            MacCaptureService(
                screens,
                hasScreenRecordingPermission = (fun () -> true),
                hasGuiSession = (fun () -> true)
            ) :> ICaptureService

        let result = service.CaptureScreenAsync(999) |> Async.RunSynchronously
        Assert.Equal(Error(CaptureError.ScreenNotFound 999), result)

    [<Fact>]
    let ``MacCaptureErrorMapper maps native codes accurately`` () =
        Assert.Equal(CaptureError.PermissionDenied, MacCaptureErrorMapper.fromNativeCode MacNative.CaptureErrPermissionDenied)
        Assert.Equal(CaptureError.UserCancelled, MacCaptureErrorMapper.fromNativeCode MacNative.CaptureErrUserCancelled)
        Assert.Equal(CaptureError.SurfaceIsEmpty, MacCaptureErrorMapper.fromNativeCode MacNative.CaptureErrSurfaceEmpty)
        Assert.Equal(CaptureError.CaptureApiNotAvailable, MacCaptureErrorMapper.fromNativeCode MacNative.CaptureErrApiUnavailable)
        Assert.Equal(CaptureError.ScreenNotFound -1, MacCaptureErrorMapper.fromNativeCode MacNative.CaptureErrScreenNotFound)
        match MacCaptureErrorMapper.fromNativeCode MacNative.CaptureErrUnknown with
        | CaptureError.Unknown _ -> ()
        | other -> Assert.Fail(sprintf "Expected Unknown, got %A" other)

    [<Fact>]
    let ``CaptureDisplay falls back to CGDisplayCreateImage when SCK is unavailable`` () =
        let mutable cgCalled = false
        let screens = MacScreenEnumerator()
        let service =
            MacCaptureService(
                screens,
                hasScreenRecordingPermission = (fun () -> true),
                hasGuiSession = (fun () -> true),
                captureSck = (fun _ _ _ _ _ -> (MacNative.CaptureErrApiUnavailable, 0, 0, 0)),
                captureCg = (fun _ buf ->
                    cgCalled <- true
                    buf.[0] <- 0x11uy
                    buf.[1] <- 0x22uy
                    buf.[2] <- 0x33uy
                    buf.[3] <- 0xFFuy
                    (MacNative.CaptureOk, 4, 2, 16))
            )

        match service.CaptureDisplay(sampleDetail) with
        | Error err -> Assert.Fail(sprintf "Expected Ok from CG fallback, got %A" err)
        | Ok res ->
            Assert.True(cgCalled)
            Assert.Equal(4, res.Width)
            Assert.Equal(2, res.Height)
            Assert.Equal(16, res.Stride)
            Assert.Equal(0x11uy, res.Pixels.[0])
            Assert.Equal(0xFFuy, res.Pixels.[3])

    [<Fact>]
    let ``CaptureDisplay does NOT fall back to CG when permission denied or user cancelled`` () =
        let mutable cgCalled = false
        let screens = MacScreenEnumerator()

        let deniedService =
            MacCaptureService(
                screens,
                hasScreenRecordingPermission = (fun () -> true),
                hasGuiSession = (fun () -> true),
                captureSck = (fun _ _ _ _ _ -> (MacNative.CaptureErrPermissionDenied, 0, 0, 0)),
                captureCg = (fun _ _ ->
                    cgCalled <- true
                    (MacNative.CaptureOk, 4, 2, 16))
            )

        Assert.Equal(Error CaptureError.PermissionDenied, deniedService.CaptureDisplay(sampleDetail))
        Assert.False(cgCalled)

        let cancelledService =
            MacCaptureService(
                screens,
                hasScreenRecordingPermission = (fun () -> true),
                hasGuiSession = (fun () -> true),
                captureSck = (fun _ _ _ _ _ -> (MacNative.CaptureErrUserCancelled, 0, 0, 0)),
                captureCg = (fun _ _ ->
                    cgCalled <- true
                    (MacNative.CaptureOk, 4, 2, 16))
            )

        Assert.Equal(Error CaptureError.UserCancelled, cancelledService.CaptureDisplay(sampleDetail))
        Assert.False(cgCalled)

    [<Fact>]
    let ``MacVirtualScreenStitcher combines negative-coordinate mixed-DPI displays`` () =
        // Màn trái 2x2 @ 1x tại X=-2, Y=0 (màu đỏ BGRA: 0,0,255,255)
        let leftPixels = Array.init (2 * 2 * 4) (fun i -> match i % 4 with | 2 | 3 -> 255uy | _ -> 0uy)
        let left =
            {
              Pixels = leftPixels
              Width = 2
              Height = 2
              Stride = 8
              PixelFormat = PixelFormat.Bgra32
              VirtualBounds = { X = -2.0; Y = 0.0; Width = 2.0; Height = 2.0 }
              ScaleFactor = ScaleFactor.Create 1.0
              ScreenIndex = 0
            }

        // Màn phải 4x4 @ 2x tại X=0, Y=0 (màu xanh dương BGRA: 255,0,0,255)
        let rightPixels = Array.init (4 * 4 * 4) (fun i -> match i % 4 with | 0 | 3 -> 255uy | _ -> 0uy)
        let right =
            {
              Pixels = rightPixels
              Width = 4
              Height = 4
              Stride = 16
              PixelFormat = PixelFormat.Bgra32
              VirtualBounds = { X = 0.0; Y = 0.0; Width = 2.0; Height = 2.0 }
              ScaleFactor = ScaleFactor.Create 2.0
              ScreenIndex = 1
            }

        match MacVirtualScreenStitcher.stitch [ left; right ] with
        | Error err -> Assert.Fail(sprintf "Expected stitched result, got %A" err)
        | Ok composite ->
            Assert.Equal(-2.0, composite.VirtualBounds.X, 6)
            Assert.Equal(4.0, composite.VirtualBounds.Width, 6)
            Assert.Equal(2.0, composite.ScaleFactor.Value, 6)
            Assert.Equal(8, composite.Width)
            Assert.Equal(4, composite.Height)
            // Pixel (0,0) thuộc màn trái -> đỏ
            Assert.Equal(0uy, composite.Pixels.[0])
            Assert.Equal(255uy, composite.Pixels.[2])
            Assert.Equal(255uy, composite.Pixels.[3])
            // Pixel (4,0) thuộc màn phải -> xanh dương
            let rightOff = 4 * 4
            Assert.Equal(255uy, composite.Pixels.[rightOff])
            Assert.Equal(0uy, composite.Pixels.[rightOff + 2])
            Assert.Equal(255uy, composite.Pixels.[rightOff + 3])

    [<Fact>]
    let ``CaptureDisplay calibrates ScaleFactor from actual output width on retry`` () =
        let bounds = { X = 0.0; Y = 0.0; Width = 10.0; Height = 6.0 }
        let detail =
            {
              Info =
                {
                  Index = 1
                  Name = "Scaled Display"
                  IsPrimary = false
                  VirtualBounds = bounds
                  PhysicalBounds = ScreenInfo.ComputePhysicalBounds bounds (ScaleFactor.Create 1.0)
                  ScaleFactor = ScaleFactor.Create 1.0
                }
              DisplayId = 2u
              SafeAreaInsetTop = 0.0
              VisibleBounds = bounds
            }

        let mutable calls = 0
        let screens = MacScreenEnumerator()
        let service =
            MacCaptureService(
                screens,
                hasScreenRecordingPermission = (fun () -> true),
                hasGuiSession = (fun () -> true),
                captureSck = (fun _ _ _ _ _ ->
                    calls <- calls + 1
                    if calls = 1 then
                        (MacNative.CaptureErrBufferTooSmall, 15, 9, 60)
                    else
                        (MacNative.CaptureOk, 15, 9, 60))
            )

        match service.CaptureDisplay(detail) with
        | Error err -> Assert.Fail(sprintf "Expected Ok after retry, got %A" err)
        | Ok res ->
            Assert.Equal(2, calls)
            Assert.Equal(15, res.Width)
            Assert.Equal(9, res.Height)
            Assert.Equal(1.5, res.ScaleFactor.Value, 6)

    [<Fact>]
    let ``CaptureAllScreensAsync returns CaptureApiNotAvailable when headless`` () =
        let screens = MacScreenEnumerator()
        let service =
            MacCaptureService(
                screens,
                hasScreenRecordingPermission = (fun () -> true),
                hasGuiSession = (fun () -> false)
            ) :> ICaptureService

        let result = service.CaptureAllScreensAsync() |> Async.RunSynchronously
        Assert.Equal(Error CaptureError.CaptureApiNotAvailable, result)

    [<Fact>]
    let ``CaptureAllScreensAsync returns PermissionDenied when TCC access is missing`` () =
        let screens = MacScreenEnumerator()
        let service =
            MacCaptureService(
                screens,
                hasScreenRecordingPermission = (fun () -> false),
                hasGuiSession = (fun () -> true)
            ) :> ICaptureService

        let result = service.CaptureAllScreensAsync() |> Async.RunSynchronously
        Assert.Equal(Error CaptureError.PermissionDenied, result)
