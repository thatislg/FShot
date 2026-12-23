namespace FShot.Platform.Linux.X11

open System
open System.Runtime.InteropServices
open FShot.Core.Domain
open FShot.Core.Geometry

module private NativeX11Capture =
    [<DllImport("libX11.so.6")>]
    extern IntPtr XOpenDisplay(string displayName)

    [<DllImport("libX11.so.6")>]
    extern int XDefaultScreen(IntPtr display)

    [<DllImport("libX11.so.6")>]
    extern IntPtr XDefaultRootWindow(IntPtr display)

    [<DllImport("libX11.so.6")>]
    extern int XDisplayWidth(IntPtr display, int screenNumber)

    [<DllImport("libX11.so.6")>]
    extern int XDisplayHeight(IntPtr display, int screenNumber)

    [<DllImport("libX11.so.6")>]
    extern IntPtr XGetImage(
        IntPtr display,
        IntPtr drawable,
        int x,
        int y,
        uint width,
        uint height,
        unativeint planeMask,
        int format)

    [<DllImport("libX11.so.6")>]
    extern int XDestroyImage(IntPtr image)

    [<DllImport("libX11.so.6")>]
    extern int XCloseDisplay(IntPtr display)

/// Struct `XImage` (phần cố định, không gồm function table — đủ để đọc `data`).
[<Struct; StructLayout(LayoutKind.Sequential)>]
type private XImage =
    val Width: int
    val Height: int
    val XOffset: int
    val Format: int
    val Data: IntPtr
    val ByteOrder: int
    val BitmapUnit: int
    val BitmapBitOrder: int
    val BitmapPad: int
    val Depth: int
    val BytesPerLine: int
    val BitsPerPixel: int
    val RedMask: unativeint
    val GreenMask: unativeint
    val BlueMask: unativeint
    val ObData: IntPtr

/// Chụp màn hình X11 qua `XGetImage` (fallback tương thích 100%).
/// Xem tài liệu 05_01_X11ScreenAndCapture.md, mục 2.
type X11CaptureService(screens: FShot.Platform.Abstractions.Screen.IScreenEnumerator) =

    let zPixmap = 2
    let allPlanes = ~~~0un

    /// Chuẩn hóa kênh Alpha về 0xFF (X11 depth 24 thường để Alpha = 0x00, khiến Skia tưởng ảnh trong suốt).
    let normalizeAlpha (pixels: byte[]) =
        for i in 0 .. 3 .. pixels.Length - 4 do
            pixels[i + 3] <- 0xFFuy

    let captureRect (x: int) (y: int) (width: int) (height: int) (bounds: Rect) (scale: ScaleFactor) (screenIndex: int) : Result<CaptureResult, CaptureError> =
        if width <= 0 || height <= 0 then
            Error CaptureError.SurfaceIsEmpty
        else
            let display = NativeX11Capture.XOpenDisplay(null)
            if display = IntPtr.Zero then
                Error CaptureError.CaptureApiNotAvailable
            else
                try
                    let root = NativeX11Capture.XDefaultRootWindow(display)
                    let image =
                        NativeX11Capture.XGetImage(display, root, x, y, uint32 width, uint32 height, allPlanes, zPixmap)
                    if image = IntPtr.Zero then
                        Error CaptureError.CaptureApiNotAvailable
                    else
                        try
                            let info = Marshal.PtrToStructure<XImage>(image)
                            let bytesPerPixel = info.BitsPerPixel / 8
                            if bytesPerPixel <> 4 then
                                Error(CaptureError.Unknown(sprintf "Unsupported bits_per_pixel: %d" info.BitsPerPixel))
                            else
                                let totalBytes = width * height * 4
                                let pixels = Array.zeroCreate<byte> totalBytes
                                if info.BytesPerLine = width * 4 then
                                    Marshal.Copy(info.Data, pixels, 0, totalBytes)
                                else
                                    // Xử lý stride khác bytesPerLine.
                                    for row in 0 .. height - 1 do
                                        Marshal.Copy(
                                            IntPtr.Add(info.Data, row * info.BytesPerLine),
                                            pixels,
                                            row * width * 4,
                                            width * 4)
                                normalizeAlpha pixels
                                Ok {
                                    Pixels = pixels
                                    Width = width
                                    Height = height
                                    Stride = width * 4
                                    PixelFormat = PixelFormat.Bgra32
                                    VirtualBounds = bounds
                                    ScaleFactor = scale
                                    ScreenIndex = screenIndex
                                }
                        finally
                            NativeX11Capture.XDestroyImage(image) |> ignore
                finally
                    NativeX11Capture.XCloseDisplay(display) |> ignore

    interface ICaptureService with
        member _.CaptureScreenAsync(screenIndex) =
            async {
                match screens.GetScreens() |> List.tryFind (fun s -> s.Index = screenIndex) with
                | Some screen ->
                    let s = screen.ScaleFactor.Value
                    let x = int (Math.Round(screen.VirtualBounds.X * s))
                    let y = int (Math.Round(screen.VirtualBounds.Y * s))
                    let w = int (Math.Round(screen.VirtualBounds.Width * s))
                    let h = int (Math.Round(screen.VirtualBounds.Height * s))
                    return captureRect x y w h screen.VirtualBounds screen.ScaleFactor screenIndex
                | None -> return Error(CaptureError.ScreenNotFound screenIndex)
            }

        member _.CaptureCursorScreenAsync() =
            async {
                match screens.TryGetScreenAtCursor() with
                | Some screen ->
                    let s = screen.ScaleFactor.Value
                    let x = int (Math.Round(screen.VirtualBounds.X * s))
                    let y = int (Math.Round(screen.VirtualBounds.Y * s))
                    let w = int (Math.Round(screen.VirtualBounds.Width * s))
                    let h = int (Math.Round(screen.VirtualBounds.Height * s))
                    return captureRect x y w h screen.VirtualBounds screen.ScaleFactor screen.Index
                | None -> return Error CaptureError.CaptureApiNotAvailable
            }

        member _.CaptureVirtualScreenAsync() =
            async {
                let bounds = screens.GetVirtualScreenBounds()
                if bounds.Width <= 0.0 || bounds.Height <= 0.0 then
                    return Error CaptureError.CaptureApiNotAvailable
                else
                    let scale = ScaleFactor.Create 1.0
                    let w = int (Math.Round bounds.Width)
                    let h = int (Math.Round bounds.Height)
                    return captureRect 0 0 w h bounds scale 0
            }

        member this.CaptureAllScreensAsync() =
            async {
                let allScreens = screens.GetScreens()
                if List.isEmpty allScreens then
                    return Error CaptureError.CaptureApiNotAvailable
                else
                    let results = ResizeArray<CaptureResult>()
                    let mutable firstErr: CaptureError option = None
                    for s in allScreens do
                        if firstErr.IsNone then
                            let! res = (this :> ICaptureService).CaptureScreenAsync s.Index
                            match res with
                            | Ok r -> results.Add(r)
                            | Error e -> firstErr <- Some e
                    match firstErr with
                    | Some e -> return Error e
                    | None -> return Ok (Seq.toList results)
            }
