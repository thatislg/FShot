namespace FShot.Platform.Common.Capture

open FShot.Core.Domain
open FShot.Core.Geometry
open FShot.Platform.Abstractions.Screen

/// Stub ICaptureService dùng cho headless UI test và fallback đa nền tảng.
/// Nhận `IScreenEnumerator` thay vì gọi tĩnh `ScreenEnumeration` của Win32.
type StubCaptureService(screens: IScreenEnumerator) =
    interface ICaptureService with

        member _.CaptureScreenAsync(screenIndex: int) =
            async {
                match screens.GetScreens() |> List.tryFind (fun s -> s.Index = screenIndex) with
                | Some screen ->
                    let fillColor =
                        if screen.IsPrimary then
                            (255uy, 0uy, 0uy, 255uy) // Đỏ
                        else
                            (0uy, 0uy, 255uy, 255uy) // Xanh lam

                    let result =
                        BitmapAdapter.createStubCaptureResult
                            screen.VirtualBounds
                            screen.ScaleFactor
                            screen.Index
                            fillColor

                    return Ok result
                | None ->
                    return Error(CaptureError.ScreenNotFound screenIndex)
            }

        member _.CaptureCursorScreenAsync() =
            async {
                let all = screens.GetScreens()

                if List.isEmpty all then
                    return Error CaptureError.CaptureApiNotAvailable
                else
                    let screen =
                        screens.TryGetScreenAtCursor()
                        |> Option.defaultValue (List.head all)

                    let fillColor = (0uy, 255uy, 0uy, 255uy) // Xanh lục

                    let result =
                        BitmapAdapter.createStubCaptureResult
                            screen.VirtualBounds
                            screen.ScaleFactor
                            screen.Index
                            fillColor

                    return Ok result
            }

        member _.CaptureVirtualScreenAsync() =
            async {
                let bounds = screens.GetVirtualScreenBounds()

                if bounds.Width <= 0.0 || bounds.Height <= 0.0 then
                    return Error CaptureError.CaptureApiNotAvailable
                else
                    let fillColor = (64uy, 64uy, 64uy, 255uy) // Xám đậm

                    let result =
                        BitmapAdapter.createStubCaptureResult
                            bounds
                            (ScaleFactor.Create 1.0)
                            0
                            fillColor

                    return Ok result
            }

        member this.CaptureAllScreensAsync() =
            async {
                let all = screens.GetScreens()

                if List.isEmpty all then
                    return Error CaptureError.CaptureApiNotAvailable
                else
                    let results = ResizeArray<CaptureResult>()
                    let mutable firstError = None

                    for screen in all do
                        if firstError.IsNone then
                            let! r = (this :> ICaptureService).CaptureScreenAsync(screen.Index)

                            match r with
                            | Ok capture -> results.Add(capture)
                            | Error err -> firstError <- Some err

                    match firstError with
                    | Some err -> return Error err
                    | None -> return Ok(results |> Seq.toList)
            }
