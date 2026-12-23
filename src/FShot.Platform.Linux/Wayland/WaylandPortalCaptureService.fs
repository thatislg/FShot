namespace FShot.Platform.Linux.Wayland

open System
open System.Collections.Generic
open System.IO
open FShot.Core.Domain
open FShot.Core.Geometry
open FShot.Platform.Abstractions.Screen
open FShot.Platform.Linux.Dbus
open SkiaSharp
open Tmds.DBus.Protocol

/// Hàm thuần dựng `CaptureResult` và cắt vùng pixel từ ảnh ghép của Portal (tách riêng để unit-test).
module WaylandPortalBitmap =

    /// Dựng `CaptureResult` toàn màn hình từ ảnh vật lý `(pixels, w, h)` của Portal và danh sách `ScreenInfo`.
    /// - Khi `screens` rỗng (ví dụ chạy Headless CLI trên pure Wayland không XWayland): fallback `VirtualBounds = (0, 0, w, h)`
    ///   thay vì vứt ảnh báo `SurfaceIsEmpty`.
    /// - Khi `screens` có dữ liệu: tính `ScaleFactor = float w / bounds.Width` để hỗ trợ đúng HiDPI / Fractional Scaling (125%, 150%, 200%).
    let buildVirtualCaptureResult (screens: ScreenInfo list) (pixels: byte[]) (w: int) (h: int) : Result<CaptureResult, CaptureError> =
        if isNull pixels || w <= 0 || h <= 0 || pixels.Length < w * h * 4 then
            Error CaptureError.SurfaceIsEmpty
        else
            let bounds = WaylandScreenSliceMapper.computeTotalBounds screens
            let virtualBounds, scaleFactor =
                if bounds.Width <= 0.0 || bounds.Height <= 0.0 then
                    ({ X = 0.0; Y = 0.0; Width = float w; Height = float h }, ScaleFactor.Create 1.0)
                else
                    let ratio = float w / bounds.Width
                    let safeScale = if Double.IsFinite(ratio) && ratio > 0.0 then ratio else 1.0
                    (bounds, ScaleFactor.Create safeScale)

            Ok {
                Pixels = pixels
                Width = w
                Height = h
                Stride = w * 4
                PixelFormat = PixelFormat.Bgra32
                VirtualBounds = virtualBounds
                ScaleFactor = scaleFactor
                ScreenIndex = 0
            }

    /// Cắt (crop) mảng pixel BGRA32 thực tế cho một màn hình đơn lẻ theo `WaylandSlice` (kẹp biên an toàn).
    let cropScreenCaptureResult (full: CaptureResult) (screens: ScreenInfo list) (screenIndex: int) : Result<CaptureResult, CaptureError> =
        match screens |> List.tryFind (fun s -> s.Index = screenIndex) with
        | None -> Error (CaptureError.ScreenNotFound screenIndex)
        | Some screen ->
            let totalBounds = WaylandScreenSliceMapper.computeTotalBounds screens
            if totalBounds.Width <= 0.0 || totalBounds.Height <= 0.0 then
                Error CaptureError.SurfaceIsEmpty
            else
                let slice = WaylandScreenSliceMapper.sliceForScreen totalBounds full.Width full.Height screen
                let x0 = max 0 (min (full.Width - 1) slice.SrcX)
                let y0 = max 0 (min (full.Height - 1) slice.SrcY)
                let cw = max 1 (min (full.Width - x0) slice.SrcWidth)
                let ch = max 1 (min (full.Height - y0) slice.SrcHeight)
                let dstStride = cw * 4
                let cropped = Array.zeroCreate<byte> (dstStride * ch)
                for row = 0 to ch - 1 do
                    let srcOffset = (y0 + row) * full.Stride + x0 * 4
                    let dstOffset = row * dstStride
                    Buffer.BlockCopy(full.Pixels, srcOffset, cropped, dstOffset, dstStride)

                let logicalW = max 1.0 screen.VirtualBounds.Width
                Ok {
                    Pixels = cropped
                    Width = cw
                    Height = ch
                    Stride = dstStride
                    PixelFormat = PixelFormat.Bgra32
                    VirtualBounds = screen.VirtualBounds
                    ScaleFactor = ScaleFactor.Create (float cw / logicalW)
                    ScreenIndex = screenIndex
                }

/// Chụp màn hình Wayland qua `org.freedesktop.portal.Screenshot`.
/// Xem tài liệu 06_02_WaylandCaptureAndScreenMapping.md, mục 1.1.
type WaylandPortalCaptureService(screens: IScreenEnumerator, connection: DBusConnection, fallback: ICaptureService option) =

    let screenshotInterface = "org.freedesktop.portal.Screenshot"

    /// Giải mã file PNG đã lưu về ảnh BGRA (định dạng đích Bgra8888), trích xuất Pixels/Width/Height/Stride.
    let loadBitmapPixels (path: string) : Result<byte[] * int * int, string> =
        try
            use bmp = SKBitmap.Decode(path)
            if isNull bmp then Error(sprintf "Không giải mã được PNG: %s" path)
            else
                // Ép về Bgra8888 để pixel format nhất quán với CaptureResult.PixelFormat = Bgra32.
                use bgra = bmp.Copy(SKColorType.Bgra8888)
                let px = Array.zeroCreate<byte> (bgra.Width * bgra.Height * 4)
                let ptr = bgra.GetPixels()
                if ptr = IntPtr.Zero then Error "GetPixels trả về null"
                else
                    Runtime.InteropServices.Marshal.Copy(ptr, px, 0, px.Length)
                    Ok(px, bgra.Width, bgra.Height)
        with ex -> Error ex.Message

    /// Gọi Portal Screenshot, trả về mảng pixel BGRA cục bộ (đã xóa file PNG tạm ngay sau khi nạp).
    let screenshotToBitmap () : Result<byte[] * int * int, CaptureError> =
        let executor = PortalRequestExecutor(connection)
        let opts = Dictionary<string, VariantValue>()
        opts["interactive"] <- VariantValue.Bool(false)
        opts["modal"] <- VariantValue.Bool(false)
        try
            let resp = executor.Execute("Screenshot", screenshotInterface, "sa{sv}", PortalRequestArgs.ParentWindowAndOptions("", opts), 30000)
            match PortalProtocol.mapResponseCode resp.Code with
            | Error e -> Error e
            | Ok () ->
                match resp.Results.TryGetValue("uri") with
                | true, uriValue ->
                    let uriString = uriValue.GetString()
                    let path = Uri(uriString).LocalPath
                    try
                        let r = loadBitmapPixels path
                        // Dọn dẹp file tạm ngay (chống rác đĩa; try/with phòng document portal read-only).
                        try File.Delete(path) with _ -> ()
                        match r with
                        | Ok v -> Ok v
                        | Error m -> Error(CaptureError.Unknown m)
                    with ex -> Error(CaptureError.Unknown ex.Message)
                | _ -> Error(CaptureError.Unknown "Portal response thiếu trường uri")
        with
        | :? TimeoutException as ex -> Error(CaptureError.Unknown ex.Message)
        | ex -> Error(CaptureError.Unknown ex.Message)

    /// Chụp toàn bộ Virtual Screen (ảnh ghép từ Portal).
    let captureVirtual () : Result<CaptureResult, CaptureError> =
        match screenshotToBitmap () with
        | Error e ->
            // Fallback grim trên compositor wlroots nếu Portal thất bại (trừ UserCancelled).
            match e, fallback with
            | CaptureError.UserCancelled, _ -> Error e
            | _, Some fb -> fb.CaptureVirtualScreenAsync() |> Async.RunSynchronously
            | _, None -> Error e
        | Ok (pixels, w, h) ->
            let currentScreens = screens.GetScreens()
            WaylandPortalBitmap.buildVirtualCaptureResult currentScreens pixels w h

    interface ICaptureService with
        member _.CaptureScreenAsync(screenIndex) =
            async {
                match captureVirtual () with
                | Error e -> return Error e
                | Ok full ->
                    let currentScreens = screens.GetScreens()
                    return WaylandPortalBitmap.cropScreenCaptureResult full currentScreens screenIndex
            }

        member this.CaptureCursorScreenAsync() =
            async {
                match screens.TryGetScreenAtCursor() with
                | Some screen -> return! (this :> ICaptureService).CaptureScreenAsync(screen.Index)
                | None ->
                    // Pure Wayland headless không có danh sách màn hình -> trả ảnh toàn màn hình từ Portal.
                    return captureVirtual ()
            }

        member _.CaptureVirtualScreenAsync() =
            async { return captureVirtual () }

        member _.CaptureAllScreensAsync() =
            async {
                match captureVirtual () with
                | Error e -> return Error e
                | Ok full ->
                    let currentScreens = screens.GetScreens()
                    if List.isEmpty currentScreens then
                        return Ok [ full ]
                    else
                        let results = ResizeArray<CaptureResult>()
                        let mutable firstErr: CaptureError option = None
                        for s in currentScreens do
                            if firstErr.IsNone then
                                match WaylandPortalBitmap.cropScreenCaptureResult full currentScreens s.Index with
                                | Ok r -> results.Add(r)
                                | Error e -> firstErr <- Some e
                        match firstErr with
                        | Some e -> return Error e
                        | None -> return Ok (Seq.toList results)
            }
