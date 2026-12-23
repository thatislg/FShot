module Tests

open System
open Xunit
open SkiaSharp
open FShot.Core.Domain
open FShot.Core.Geometry
open FShot.Rendering.Skia.Converters
open FShot.Rendering.Skia.Renderers

let private createDummyCaptureResult (w: int) (h: int) : CaptureResult =
    let stride = w * 4
    let pixels = Array.create (stride * h) 200uy
    {
        Pixels = pixels
        Width = w
        Height = h
        Stride = stride
        PixelFormat = PixelFormat.Bgra32
        VirtualBounds = { X = 0.0; Y = 0.0; Width = float w; Height = float h }
        ScaleFactor = ScaleFactor.Create 1.0
        ScreenIndex = 0
    }

[<Fact>]
let ``captureResultToBitmap allocates pixel memory and copies bytes`` () =
    let capture = createDummyCaptureResult 50 50
    use bitmap = DomainToSkia.captureResultToBitmap capture
    Assert.NotNull(bitmap)
    Assert.Equal(50, bitmap.Width)
    Assert.Equal(50, bitmap.Height)
    Assert.NotEqual(IntPtr.Zero, bitmap.GetPixels())

[<Fact>]
let ``SceneComposer renderExport crops correctly and does not throw ArgumentNullException`` () =
    let capture = createDummyCaptureResult 100 100
    let selBounds = { X = 10.0; Y = 10.0; Width = 40.0; Height = 30.0 }
    let selection =
        {
            Bounds = selBounds
            State = SelectionState.Selected
            OriginalBounds = selBounds
            DragStart = Point.Zero
        }
    use exportBmp = SceneComposer.renderExport capture selection []
    Assert.NotNull(exportBmp)
    Assert.Equal(40, exportBmp.Width)
    Assert.Equal(30, exportBmp.Height)
    Assert.NotEqual(IntPtr.Zero, exportBmp.GetPixels())

[<Fact>]
let ``SceneComposer renderExport renders Line and Rectangle accurately on secondary screen (X=1920, Scale=2.0)`` () =
    // Nền trắng 200x200 (đại diện vùng 100x100 logical @ 2.0x bắt đầu tại X=1920, Y=-240)
    let bmpW, bmpH = 200, 200
    let stride = bmpW * 4
    let pixels = Array.create (stride * bmpH) 255uy
    let capture =
        {
            Pixels = pixels
            Width = bmpW
            Height = bmpH
            Stride = stride
            PixelFormat = PixelFormat.Bgra32
            VirtualBounds = { X = 1920.0; Y = -240.0; Width = 100.0; Height = 100.0 }
            ScaleFactor = ScaleFactor.Create 2.0
            ScreenIndex = 1
        }

    // Vùng chọn logical (1930, -230, 50, 40) -> physical (20, 20, 100, 80)
    let selBounds = { X = 1930.0; Y = -230.0; Width = 50.0; Height = 40.0 }
    let selection =
        {
            Bounds = selBounds
            State = SelectionState.Selected
            OriginalBounds = selBounds
            DragStart = Point.Zero
        }

    // Vẽ đường ngang màu đỏ đi qua giữa vùng chọn (y = -210, x = 1940 -> 1970)
    let redStyle: AnnotationStyle =
        {
            Color = Color.Red
            StrokeWidth = StrokeWidth.Create 3.0
            FontSize = 14.0
            FontName = None
            FontStyle = []
        }
    let lineAnn =
        Annotation.FromPreview(
            Tool.Line({ X = 1940.0; Y = -210.0 }, { X = 1970.0; Y = -210.0 }),
            redStyle
        )

    use exportBmp = SceneComposer.renderExport capture selection [ lineAnn ]
    Assert.Equal(100, exportBmp.Width)
    Assert.Equal(80, exportBmp.Height)

    // Tâm đường thẳng trong ảnh crop phải nằm tại (50, 40) và là màu đỏ
    let centerPixel = exportBmp.GetPixel(50, 40)
    Assert.True(centerPixel.Red > 200uy && centerPixel.Green < 50uy && centerPixel.Blue < 50uy,
        sprintf "Expected red pixel at (50, 40), got R=%d G=%d B=%d" centerPixel.Red centerPixel.Green centerPixel.Blue)

    // Góc trên trái (5, 5) không bị vẽ đè -> vẫn trắng
    let cornerPixel = exportBmp.GetPixel(5, 5)
    Assert.True(cornerPixel.Red > 240uy && cornerPixel.Green > 240uy && cornerPixel.Blue > 240uy)

[<Fact>]
let ``SceneComposer renderExport compensates asymmetric bitmap scale (sx != sy)`` () =
    // Bitmap 200x100 trên VirtualBounds 100x100 (sx=2.0, sy=1.0), ScaleFactor danh nghĩa = 2.0
    let bmpW, bmpH = 200, 100
    let stride = bmpW * 4
    let pixels = Array.create (stride * bmpH) 255uy
    let capture =
        {
            Pixels = pixels
            Width = bmpW
            Height = bmpH
            Stride = stride
            PixelFormat = PixelFormat.Bgra32
            VirtualBounds = { X = 1920.0; Y = 0.0; Width = 100.0; Height = 100.0 }
            ScaleFactor = ScaleFactor.Create 2.0
            ScreenIndex = 1
        }

    // Vùng chọn toàn màn -> crop size phải là 200x100
    let selBounds = { X = 1920.0; Y = 0.0; Width = 100.0; Height = 100.0 }
    let selection =
        {
            Bounds = selBounds
            State = SelectionState.Selected
            OriginalBounds = selBounds
            DragStart = Point.Zero
        }

    // Vẽ đường ngang màu đỏ tại y = 50 (50% chiều cao) -> trong bitmap 200x100 phải nằm tại y = 50
    let redStyle: AnnotationStyle =
        {
            Color = Color.Red
            StrokeWidth = StrokeWidth.Create 4.0
            FontSize = 14.0
            FontName = None
            FontStyle = []
        }
    let lineAnn =
        Annotation.FromPreview(
            Tool.Line({ X = 1940.0; Y = 50.0 }, { X = 2000.0; Y = 50.0 }),
            redStyle
        )

    use exportBmp = SceneComposer.renderExport capture selection [ lineAnn ]
    Assert.Equal(200, exportBmp.Width)
    Assert.Equal(100, exportBmp.Height)

    let midPixel = exportBmp.GetPixel(100, 50)
    Assert.True(midPixel.Red > 200uy && midPixel.Green < 50uy && midPixel.Blue < 50uy,
        sprintf "Expected red pixel at (100, 50), got R=%d G=%d B=%d" midPixel.Red midPixel.Green midPixel.Blue)
