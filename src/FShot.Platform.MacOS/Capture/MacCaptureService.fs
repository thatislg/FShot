namespace FShot.Platform.MacOS.Capture

open System
open FShot.Core.Domain
open FShot.Core.Geometry
open FShot.Platform.Abstractions.Screen
open FShot.Platform.MacOS
open FShot.Platform.MacOS.Environment
open FShot.Platform.MacOS.Screen

/// Ánh xạ mã lỗi chụp màn hình native sang `CaptureError` chuẩn của `FShot.Core`.
module MacCaptureErrorMapper =

    let fromNativeCode (code: int) : CaptureError =
        match code with
        | MacNative.CaptureErrPermissionDenied -> CaptureError.PermissionDenied
        | MacNative.CaptureErrUserCancelled -> CaptureError.UserCancelled
        | MacNative.CaptureErrScreenNotFound -> CaptureError.ScreenNotFound -1
        | MacNative.CaptureErrSurfaceEmpty -> CaptureError.SurfaceIsEmpty
        | MacNative.CaptureErrApiUnavailable -> CaptureError.CaptureApiNotAvailable
        | other -> CaptureError.Unknown(sprintf "ScreenCaptureKit failed with code %d." other)

    /// Chỉ fallback sang `CGDisplayCreateImage` khi `ScreenCaptureKit` không khả dụng
    /// hoặc gặp lỗi khởi tạo/kỹ thuật — tuyệt đối KHÔNG fallback khi thiếu quyền hoặc bị user hủy.
    let shouldFallbackToCg (code: int) : bool =
        code = MacNative.CaptureErrApiUnavailable
        || code = MacNative.CaptureErrUnknown

/// Ghép nhiều `CaptureResult` thành một bề mặt `VirtualBounds` duy nhất (hỗ trợ tọa độ âm & mixed-DPI).
module MacVirtualScreenStitcher =

    let stitch (results: CaptureResult list) : Result<CaptureResult, CaptureError> =
        match results with
        | [] -> Error CaptureError.SurfaceIsEmpty
        | [ single ] -> Ok single
        | first :: rest ->
            let minX, minY, maxX, maxY, maxScale =
                rest
                |> List.fold
                    (fun (lx, ty, rx, by, ms) r ->
                        (Math.Min(lx, r.VirtualBounds.Left),
                         Math.Min(ty, r.VirtualBounds.Top),
                         Math.Max(rx, r.VirtualBounds.Right),
                         Math.Max(by, r.VirtualBounds.Bottom),
                         Math.Max(ms, r.ScaleFactor.Value)))
                    (first.VirtualBounds.Left,
                     first.VirtualBounds.Top,
                     first.VirtualBounds.Right,
                     first.VirtualBounds.Bottom,
                     first.ScaleFactor.Value)

            let virtualBounds =
                {
                  X = minX
                  Y = minY
                  Width = maxX - minX
                  Height = maxY - minY
                }

            let canvasW = int (Math.Round(virtualBounds.Width * maxScale))
            let canvasH = int (Math.Round(virtualBounds.Height * maxScale))
            let stride = canvasW * 4
            let totalBytes = int64 stride * int64 canvasH

            if canvasW <= 0 || canvasH <= 0 then
                Error CaptureError.SurfaceIsEmpty
            elif totalBytes <= 0L || totalBytes > int64 Int32.MaxValue then
                Error(CaptureError.Unknown "Virtual screen composite exceeds managed buffer limit.")
            else
                let canvas = Array.zeroCreate<byte> (int totalBytes)

                for r in results do
                    let dstX0 = int (Math.Round((r.VirtualBounds.X - minX) * maxScale))
                    let dstY0 = int (Math.Round((r.VirtualBounds.Y - minY) * maxScale))
                    let dstW = int (Math.Round(r.VirtualBounds.Width * maxScale))
                    let dstH = int (Math.Round(r.VirtualBounds.Height * maxScale))

                    if r.Width = dstW && r.Height = dstH then
                        // Fast path: cùng scale, copy nguyên từng hàng byte BGRA8888
                        let copyBytes = Math.Min(r.Stride, dstW * 4)
                        for y in 0 .. dstH - 1 do
                            let dstY = dstY0 + y
                            if dstY >= 0 && dstY < canvasH && dstX0 >= 0 && dstX0 + dstW <= canvasW then
                                let srcOff = y * r.Stride
                                let dstOff = dstY * stride + dstX0 * 4
                                Buffer.BlockCopy(r.Pixels, srcOff, canvas, dstOff, copyBytes)
                    else
                        // Mixed-DPI path: nearest-neighbor scaling vào canvas maxScale
                        for y in 0 .. dstH - 1 do
                            let dstY = dstY0 + y
                            if dstY >= 0 && dstY < canvasH then
                                let srcY = Math.Min(r.Height - 1, (y * r.Height) / Math.Max(1, dstH))
                                let srcRowOff = srcY * r.Stride
                                let dstRowOff = dstY * stride
                                for x in 0 .. dstW - 1 do
                                    let dstX = dstX0 + x
                                    if dstX >= 0 && dstX < canvasW then
                                        let srcX = Math.Min(r.Width - 1, (x * r.Width) / Math.Max(1, dstW))
                                        let srcOff = srcRowOff + srcX * 4
                                        let dstOff = dstRowOff + dstX * 4
                                        canvas.[dstOff] <- r.Pixels.[srcOff]
                                        canvas.[dstOff + 1] <- r.Pixels.[srcOff + 1]
                                        canvas.[dstOff + 2] <- r.Pixels.[srcOff + 2]
                                        canvas.[dstOff + 3] <- r.Pixels.[srcOff + 3]

                Ok
                    {
                      Pixels = canvas
                      Width = canvasW
                      Height = canvasH
                      Stride = stride
                      PixelFormat = PixelFormat.Bgra32
                      VirtualBounds = virtualBounds
                      ScaleFactor = ScaleFactor.Create maxScale
                      ScreenIndex = -1
                    }

/// Dịch vụ chụp màn hình macOS sử dụng `ScreenCaptureKit`
/// (`SCScreenshotManager` trên macOS 14+, `SCStream` single-frame trên macOS 12.3–13.x),
/// có fallback `CGDisplayCreateImage` và chụp song song đa màn hình.
/// Xem tài liệu 02_02_ScreenCaptureAndColorSpace.md, mục 1–4.
type MacCaptureService
    (
        screens: MacScreenEnumerator,
        ?hasScreenRecordingPermission: unit -> bool,
        ?hasGuiSession: unit -> bool,
        ?captureSck: uint32 -> int -> int -> bool -> byte[] -> int * int * int * int,
        ?captureCg: uint32 -> byte[] -> int * int * int * int
    ) =

    let defaultCheckPermission () : bool =
        match MacTccPermissionHelper.ensureScreenRecordingPermissionOnce () with
        | ScreenCapturePermissionStatus.Granted -> true
        | ScreenCapturePermissionStatus.DeniedPromptRequested
        | ScreenCapturePermissionStatus.DeniedAlreadyRequested -> false

    let checkPermission =
        defaultArg hasScreenRecordingPermission defaultCheckPermission

    let checkGuiSession =
        defaultArg hasGuiSession MacNative.hasGuiSession

    let runSck =
        defaultArg captureSck MacNative.captureDisplaySck

    let runCg =
        defaultArg captureCg MacNative.captureDisplayCg

    /// Tự hiệu chuẩn `ScaleFactor` theo tỷ lệ thực tế `outW / VirtualBounds.Width`
    /// để chịu được chế độ scaled không chuẩn hoặc fallback CoreGraphics.
    let computeCalibratedScale (detail: MacDisplayDetail) (outW: int) : ScaleFactor =
        if outW > 0 && detail.Info.VirtualBounds.Width > 0.0 then
            ScaleFactor.Create(float outW / detail.Info.VirtualBounds.Width)
        else
            detail.Info.ScaleFactor

    let buildResult (detail: MacDisplayDetail) (pixels: byte[]) (w: int) (h: int) (stride: int) : CaptureResult =
        {
          Pixels = pixels
          Width = w
          Height = h
          Stride = stride
          PixelFormat = PixelFormat.Bgra32
          VirtualBounds = detail.Info.VirtualBounds
          ScaleFactor = computeCalibratedScale detail w
          ScreenIndex = detail.Info.Index
        }

    let tryCaptureWithRetry
        (detail: MacDisplayDetail)
        (physW: int)
        (physH: int)
        (invoke: int -> int -> byte[] -> int * int * int * int)
        : Choice<CaptureResult, int> =
        let initialBytes = int64 physW * int64 physH * 4L
        if initialBytes <= 0L || initialBytes > int64 Int32.MaxValue then
            Choice2Of2 MacNative.CaptureErrUnknown
        else
            let buffer = Array.zeroCreate<byte> (int initialBytes)
            let status, outW, outH, outStride = invoke physW physH buffer

            if status = MacNative.CaptureOk then
                Choice1Of2(buildResult detail buffer outW outH outStride)
            elif status = MacNative.CaptureErrBufferTooSmall && outW > 0 && outH > 0 then
                let retryBytes = int64 outW * int64 outH * 4L
                if retryBytes <= 0L || retryBytes > int64 Int32.MaxValue then
                    Choice2Of2 MacNative.CaptureErrUnknown
                else
                    let retryBuffer = Array.zeroCreate<byte> (int retryBytes)
                    let retryStatus, rw, rh, rstride = invoke outW outH retryBuffer

                    if retryStatus = MacNative.CaptureOk then
                        Choice1Of2(buildResult detail retryBuffer rw rh rstride)
                    else
                        Choice2Of2 retryStatus
            else
                Choice2Of2 status

    let captureDisplay (detail: MacDisplayDetail) : Result<CaptureResult, CaptureError> =
        let physW, physH = detail.Info.PhysicalSize
        if physW <= 0 || physH <= 0 then
            Error CaptureError.SurfaceIsEmpty
        else
            match tryCaptureWithRetry detail physW physH (fun w h buf -> runSck detail.DisplayId w h false buf) with
            | Choice1Of2 result -> Ok result
            | Choice2Of2 sckStatus when MacCaptureErrorMapper.shouldFallbackToCg sckStatus ->
                match tryCaptureWithRetry detail physW physH (fun _ _ buf -> runCg detail.DisplayId buf) with
                | Choice1Of2 fallbackResult -> Ok fallbackResult
                | Choice2Of2 cgStatus when cgStatus = MacNative.CaptureErrScreenNotFound ->
                    Error(CaptureError.ScreenNotFound detail.Info.Index)
                | Choice2Of2 cgStatus ->
                    Error(MacCaptureErrorMapper.fromNativeCode cgStatus)
            | Choice2Of2 sckStatus when sckStatus = MacNative.CaptureErrScreenNotFound ->
                Error(CaptureError.ScreenNotFound detail.Info.Index)
            | Choice2Of2 sckStatus ->
                Error(MacCaptureErrorMapper.fromNativeCode sckStatus)

    /// Chụp một `MacDisplayDetail` bất kỳ (hỗ trợ test trực tiếp logic fallback).
    member _.CaptureDisplay(detail: MacDisplayDetail) : Result<CaptureResult, CaptureError> =
        if not (checkGuiSession ()) then
            Error CaptureError.CaptureApiNotAvailable
        elif not (checkPermission ()) then
            Error CaptureError.PermissionDenied
        else
            captureDisplay detail

    interface ICaptureService with
        member this.CaptureScreenAsync(screenIndex: int) =
            async {
                if not (checkGuiSession ()) then
                    return Error CaptureError.CaptureApiNotAvailable
                elif not (checkPermission ()) then
                    return Error CaptureError.PermissionDenied
                else
                    let details = screens.GetDisplayDetails()
                    match details |> List.tryFind (fun d -> d.Info.Index = screenIndex) with
                    | None -> return Error(CaptureError.ScreenNotFound screenIndex)
                    | Some detail -> return captureDisplay detail
            }

        member this.CaptureCursorScreenAsync() =
            async {
                let targetIndex =
                    match (screens :> IScreenEnumerator).TryGetScreenAtCursor() with
                    | Some s -> s.Index
                    | None ->
                        match screens.GetDisplayDetails() |> List.tryFind (fun d -> d.Info.IsPrimary) with
                        | Some p -> p.Info.Index
                        | None -> 0

                return! (this :> ICaptureService).CaptureScreenAsync(targetIndex)
            }

        member _.CaptureVirtualScreenAsync() =
            async {
                if not (checkGuiSession ()) then
                    return Error CaptureError.CaptureApiNotAvailable
                elif not (checkPermission ()) then
                    return Error CaptureError.PermissionDenied
                else
                    let details = screens.GetDisplayDetails()
                    match details with
                    | [] -> return Error CaptureError.SurfaceIsEmpty
                    | [ single ] -> return captureDisplay single
                    | many ->
                        // Chụp song song tất cả các display active cho cùng thời điểm freeze-frame.
                        let! results =
                            many
                            |> List.map (fun d -> async { return captureDisplay d })
                            |> Async.Parallel

                        let firstError =
                            results
                            |> Array.tryPick (function
                                | Error err -> Some err
                                | Ok _ -> None)

                        match firstError with
                        | Some err -> return Error err
                        | None ->
                            let captured =
                                results
                                |> Array.choose (function
                                    | Ok r -> Some r
                                    | Error _ -> None)
                                |> Array.toList

                            return MacVirtualScreenStitcher.stitch captured
            }

        member _.CaptureAllScreensAsync() =
            async {
                if not (checkGuiSession ()) then
                    return Error CaptureError.CaptureApiNotAvailable
                elif not (checkPermission ()) then
                    return Error CaptureError.PermissionDenied
                else
                    let details = screens.GetDisplayDetails()

                    match details with
                    | [] -> return Error CaptureError.SurfaceIsEmpty
                    | many ->
                        let! results =
                            many
                            |> List.map (fun d -> async { return captureDisplay d })
                            |> Async.Parallel

                        let firstError =
                            results
                            |> Array.tryPick (function
                                | Error err -> Some err
                                | Ok _ -> None)

                        match firstError with
                        | Some err -> return Error err
                        | None ->
                            let captured =
                                results
                                |> Array.choose (function
                                    | Ok r -> Some r
                                    | Error _ -> None)
                                |> Array.toList

                            return Ok captured
            }
