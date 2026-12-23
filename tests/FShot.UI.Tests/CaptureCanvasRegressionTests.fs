// Regression tests cho CaptureCanvas.
// Đây là smoke-test cấp UI để phát hiện degradation nghiêm trọng trong luồng headless:
// - Khởi tạo Avalonia headless session.
// - Tạo Window chứa CaptureCanvas.
// - Set capture result và overlay state.
// - Kiểm tra RenderModel sinh ra từ state có Selection, ToolbarVisible và Annotations.
module FShot.UI.Tests.CaptureCanvasRegressionTests

open System
open System.Threading
open Avalonia
open Avalonia.Controls
open Avalonia.Headless
open Avalonia.Media.Imaging
open Avalonia.Threading
open FShot.Core.Domain
open FShot.Core.Geometry
open FShot.Core.State
open FShot.Core.State.OverlayStateLogic
open FShot.UI.SkiaCanvas
open Xunit

let private makeCaptureResult (width: int) (height: int) (scale: float) : CaptureResult =
    let stride = width * 4
    {
      Pixels = Array.zeroCreate (stride * height)
      Width = width
      Height = height
      Stride = stride
      PixelFormat = PixelFormat.Bgra32
      VirtualBounds = { X = 0.0; Y = 0.0; Width = float width; Height = float height }
      ScaleFactor = ScaleFactor.Create scale
      ScreenIndex = 0
    }

let private makeOverlayState (bounds: Rect) (annotations: Annotation list) : OverlayState =
    let capture = makeCaptureResult 400 300 1.0
    let config = ConfigSnapshot.Default
    let state = init capture config
    let selection = { Selection.Empty with State = SelectionState.Selected; Bounds = bounds }
    { state with
        Selection = selection
        History = state.History.Push { Annotations = annotations; CounterIndex = 1; SelectedId = None }
        CurrentTool = LineTool }

let private runSmokeTest () : bool * string =
    let selectionBounds = { X = 50.0; Y = 100.0; Width = 400.0; Height = 60.0 }
    let annotation =
        Annotation.FromPreview(
            Tool.Line({ X = 60.0; Y = 110.0 }, { X = 260.0; Y = 150.0 }),
            { Color = Color.Red
              StrokeWidth = StrokeWidth.Create 3.0
              FontSize = 14.0
              FontName = None
              FontStyle = [] }
        )

    let capture = makeCaptureResult 400 300 1.0
    let state = makeOverlayState selectionBounds [ annotation ]
    let canvas = CaptureCanvas()

    let window = Window()
    window.Content <- canvas
    window.Width <- 400.0
    window.Height <- 300.0
    window.Show()

    canvas.SetCaptureResult(capture)
    canvas.SetOverlayState(state)

    // Đợi Dispatcher xử lý InvalidateVisual đã post và render timer.
    Dispatcher.UIThread.RunJobs(DispatcherPriority.Normal)
    AvaloniaHeadlessPlatform.ForceRenderTimerTick(1)
    Dispatcher.UIThread.RunJobs(DispatcherPriority.Render)

    // Kiểm tra RenderModel từ state có đầy đủ thông tin để render selection + toolbar + annotations.
    let renderModel = buildRenderModel state
    let hasSelection = renderModel.Selection.IsSome
    let hasToolbarVisible = renderModel.ToolbarVisible
    let hasAnnotations = not (List.isEmpty renderModel.Annotations)

    let diag =
        "HasSelection=" + string hasSelection
        + " ToolbarVisible=" + string hasToolbarVisible
        + " Annotations=" + string (List.length renderModel.Annotations)
    hasSelection && hasToolbarVisible && hasAnnotations, diag

[<Fact>]
let ``CaptureCanvas headless smoke test tạo RenderModel đầy đủ`` () =
    let task = HeadlessTestSession.session.Value.Dispatch(runSmokeTest, CancellationToken.None)
    let result, diag = task.GetAwaiter().GetResult()
    Assert.True(
        result,
        "Smoke test UI headless thất bại: " + diag
    )

[<Fact>]
let ``CaptureCanvasCoords vòng khép kín Control DIP - Virtual - Control DIP trên màn phụ Retina 2.0`` () =
    let virtualBounds = { X = 1920.0; Y = -240.0; Width = 1920.0; Height = 1080.0 }
    let viewW, viewH = 1920.0, 1080.0
    let ctrlInput = Avalonia.Point(412.5, 305.25)

    let virt = CaptureCanvasCoords.toVirtualPoint virtualBounds viewW viewH ctrlInput
    Assert.Equal(2332.5, virt.X, 4)
    Assert.Equal(65.25, virt.Y, 4)

    let ctrlBack = CaptureCanvasCoords.toControlPoint virtualBounds viewW viewH virt
    Assert.Equal(ctrlInput.X, ctrlBack.X, 4)
    Assert.Equal(ctrlInput.Y, ctrlBack.Y, 4)

    let selVirt = { X = 2020.0; Y = -140.0; Width = 300.0; Height = 200.0 }
    let selCtrl = CaptureCanvasCoords.toControlRect virtualBounds viewW viewH selVirt
    Assert.Equal(100.0, selCtrl.X, 4)
    Assert.Equal(100.0, selCtrl.Y, 4)
    Assert.Equal(300.0, selCtrl.Width, 4)
    Assert.Equal(200.0, selCtrl.Height, 4)

[<Fact>]
let ``CaptureCanvasCoords tự hiệu chuẩn khi Viewport khác VirtualBounds (custom resolution)`` () =
    let virtualBounds = { X = 1920.0; Y = 0.0; Width = 1680.0; Height = 1050.0 }
    let viewW, viewH = 1440.0, 900.0
    let ctrlInput = Avalonia.Point(720.0, 450.0)

    let virt = CaptureCanvasCoords.toVirtualPoint virtualBounds viewW viewH ctrlInput
    Assert.Equal(1920.0 + 840.0, virt.X, 4)
    Assert.Equal(525.0, virt.Y, 4)

    let ctrlBack = CaptureCanvasCoords.toControlPoint virtualBounds viewW viewH virt
    Assert.Equal(ctrlInput.X, ctrlBack.X, 4)
    Assert.Equal(ctrlInput.Y, ctrlBack.Y, 4)

[<Fact>]
let ``CaptureCanvasCoords và LogicalSelectionToPhysical khớp pixel trên màn phụ Retina và custom resolution`` () =
    // Case 1: Màn phụ Retina 2.0 (3840x2160 trên khung logical 1920x1080 ở X=1920, Y=-240)
    let retinaBounds = { X = 1920.0; Y = -240.0; Width = 1920.0; Height = 1080.0 }
    let retinaCapture: CaptureResult =
        {
          Pixels = Array.empty
          Width = 3840
          Height = 2160
          Stride = 3840 * 4
          PixelFormat = PixelFormat.Bgra32
          VirtualBounds = retinaBounds
          ScaleFactor = ScaleFactor.Create 2.0
          ScreenIndex = 1
        }
    let ctrlA = Avalonia.Point(100.0, 150.0)
    let ctrlB = Avalonia.Point(500.0, 450.0)
    let virtA = CaptureCanvasCoords.toVirtualPoint retinaBounds 1920.0 1080.0 ctrlA
    let virtB = CaptureCanvasCoords.toVirtualPoint retinaBounds 1920.0 1080.0 ctrlB
    let selRetina = { X = virtA.X; Y = virtA.Y; Width = virtB.X - virtA.X; Height = virtB.Y - virtA.Y }
    let physRetina = retinaCapture.LogicalSelectionToPhysical selRetina
    Assert.Equal(200.0, physRetina.X, 4)
    Assert.Equal(300.0, physRetina.Y, 4)
    Assert.Equal(800.0, physRetina.Width, 4)
    Assert.Equal(600.0, physRetina.Height, 4)

    // Case 2: Độ phân giải custom bất đối xứng (2560x1440 trên khung logical 1680x1050 ở X=1920)
    let customBounds = { X = 1920.0; Y = 0.0; Width = 1680.0; Height = 1050.0 }
    let customCapture: CaptureResult =
        {
          Pixels = Array.empty
          Width = 2560
          Height = 1440
          Stride = 2560 * 4
          PixelFormat = PixelFormat.Bgra32
          VirtualBounds = customBounds
          ScaleFactor = ScaleFactor.Create 2.0
          ScreenIndex = 1
        }
    let mid = CaptureCanvasCoords.toVirtualPoint customBounds 1680.0 1050.0 (Avalonia.Point(840.0, 525.0))
    let selCustom = { X = mid.X; Y = mid.Y; Width = 840.0; Height = 525.0 }
    let physCustom = customCapture.LogicalSelectionToPhysical selCustom
    Assert.Equal(1280.0, physCustom.X, 4)
    Assert.Equal(720.0, physCustom.Y, 4)
    Assert.Equal(1280.0, physCustom.Width, 4)
    Assert.Equal(720.0, physCustom.Height, 4)

[<Fact>]
let ``CaptureCanvasCoords.pinPosition macOS cộng đúng VirtualBounds.TopLeft với localDip`` () =
    let virtualBounds = { X = 1920.0; Y = -240.0; Width = 1920.0; Height = 1080.0 }
    let pos = CaptureCanvasCoords.pinPosition virtualBounds 2.0 true { X = 120.4; Y = 300.6 }
    Assert.Equal(PixelPoint(2040, 61), pos)
