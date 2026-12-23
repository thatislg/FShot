namespace FShot.UI.Windows

open System
open Avalonia
open Avalonia.Controls
open Avalonia.Input
open Avalonia.Markup.Xaml
open Avalonia.Threading
open FShot.Core.Domain
open FShot.Core.Geometry
open FShot.Platform.Abstractions.Screen
open FShot.Platform.Common.Config
open FShot.Platform.Common.Capture
open FShot.UI
open FShot.UI.SkiaCanvas
open FShot.UI.Logging

/// Cửa sổ overlay chụp màn hình.
/// Xem tài liệu 11_03_OverlayWindow.md và 11_09_OverlayStateIntegration.md.
type CaptureOverlayWindow() as this =
    inherit Window()

    let mutable canvas: CaptureCanvas option = None
    let mutable rootCanvas: Canvas option = None
    let mutable overlayState: FShot.Core.State.OverlayState option = None
    let mutable configSnapshot: ConfigSnapshot = ConfigStore.loadSnapshot()
    let mutable captureBounds: Rect option = None
    let mutable targetScreen: ScreenInfo option = None

    do
        this.InitializeComponent()
        this.ConfigureOverlayWindow()

        this.Resized.Add(fun _ -> this.SyncCanvasToClientSize())

        this.Opened.Add(fun _ ->
            let handle = this.TryGetPlatformHandle()
            let handleStr =
                if isNull handle then "none"
                else sprintf "0x%X (%s)" (handle.Handle.ToInt64()) handle.HandleDescriptor
            FShotLog.write (sprintf "[Layer:Window] Opened (handle=%s, Topmost=%b, ShowInTaskbar=%b, Decorations=%A)"
                handleStr this.Topmost this.ShowInTaskbar this.WindowDecorations)
        )
        this.Activated.Add(fun _ -> FShotLog.write "[Layer:Window] Activated")
        this.Deactivated.Add(fun _ -> FShotLog.write "[Layer:Window] Deactivated")
        this.GotFocus.Add(fun _ -> FShotLog.write "[Layer:Window] GotFocus")
        this.LostFocus.Add(fun _ -> FShotLog.write "[Layer:Window] LostFocus")

    member this.ConfigSnapshot
        with get() = configSnapshot
        and set(v) = configSnapshot <- v

    /// Bounds của vùng chụp giới hạn. None = toàn Virtual Screen.
    member this.CaptureBounds
        with get() = captureBounds
        and set(v) = captureBounds <- v

    /// Màn hình đích khi mở overlay đơn màn hình (dùng cho `ShowPreCapturedOverlayAsync`).
    member this.TargetScreen
        with get() = targetScreen
        and set(v) = targetScreen <- v

    /// Đồng bộ kích thước `RootCanvas` và `CaptureCanvas` bám sát `this.ClientSize` thực tế của OS.
    member private this.SyncCanvasToClientSize() =
        let w = this.ClientSize.Width
        let h = this.ClientSize.Height
        if w > 0.0 && h > 0.0 then
            rootCanvas |> Option.iter (fun rc ->
                rc.Width <- w
                rc.Height <- h
            )
            canvas |> Option.iter (fun c ->
                c.Width <- w
                c.Height <- h
            )

    member private this.InitializeComponent() =
        AvaloniaXamlLoader.Load(this)
        canvas <- Some (this.FindControl<CaptureCanvas>("CaptureCanvas"))
        rootCanvas <- Some (this.FindControl<Canvas>("RootCanvas"))
        FShotLog.write "CaptureOverlayWindow initialized"

    /// Cấu hình cửa sổ borderless topmost phủ đúng vùng chụp.
    member private this.ConfigureOverlayWindow() =
        this.WindowState <- WindowState.Normal
        this.WindowDecorations <- WindowDecorations.None
        this.WindowStartupLocation <- WindowStartupLocation.Manual
        this.Topmost <- true
        this.CanResize <- false
        this.ShowInTaskbar <- true

        // Flameshot-style: cửa sổ trong suốt hoàn toàn.
        // Dimming và selection được vẽ bởi CaptureCanvas trên nền trong suốt.
        // Không dùng Window.Opacity < 1.0 để tránh toàn bộ cửa sổ bị mờ.
        this.Background <- Media.Brushes.Transparent
        this.Opacity <- 1.0
        this.Cursor <- new Avalonia.Input.Cursor(StandardCursorType.Cross)

    /// Mở overlay tức thì (0ms) từ `CaptureResult` đã được chụp đóng băng trước đó,
    /// định vị khít màn hình `targetScreen` theo đúng `PhysicalBounds` & `ClientSize` thực tế.
    member this.ShowPreCapturedOverlayAsync(screen: ScreenInfo, captureResult: CaptureResult) =
        async {
            targetScreen <- Some screen
            captureBounds <- Some screen.VirtualBounds
            FShotLog.write (sprintf "ShowPreCapturedOverlayAsync: screen=%d (%s) %dx%d pixels"
                screen.Index screen.Name captureResult.Width captureResult.Height)

            let uiTask =
                Avalonia.Threading.Dispatcher.UIThread.InvokeAsync(fun () ->
                    let bounds = screen.VirtualBounds
                    let physicalBounds =
                        if screen.PhysicalBounds.Width > 0.0 && screen.PhysicalBounds.Height > 0.0 then
                            screen.PhysicalBounds
                        else
                            ScreenInfo.ComputePhysicalBounds bounds captureResult.ScaleFactor

                    FShotLog.write (sprintf "Capture bounds: X=%.0f Y=%.0f W=%.0f H=%.0f (phys X=%.0f Y=%.0f W=%.0f H=%.0f)"
                        bounds.X bounds.Y bounds.Width bounds.Height
                        physicalBounds.X physicalBounds.Y physicalBounds.Width physicalBounds.Height)

                    this.Width <- bounds.Width
                    this.Height <- bounds.Height

                    rootCanvas |> Option.iter (fun rc ->
                        rc.Width <- bounds.Width
                        rc.Height <- bounds.Height
                    )
                    canvas |> Option.iter (fun c ->
                        c.Width <- bounds.Width
                        c.Height <- bounds.Height
                        c.SetCaptureResult captureResult
                    )

                    let config = this.ConfigSnapshot
                    let state = FShot.Core.State.OverlayStateLogic.init captureResult config
                    overlayState <- Some state

                    canvas |> Option.iter (fun c -> c.SetOverlayState state)

                    this.IsVisible <- true
                    FShotLog.write "ShowPreCapturedOverlayAsync: showing window"
                    this.Show()
                    // Đặt position SAU Show() để Avalonia tuân thủ Manual startup location.
                    this.Position <- PixelPoint(int bounds.X, int bounds.Y)
                    this.Focus() |> ignore
                    this.Activate() |> ignore
                    this.Topmost <- true
                    FShotLog.write (sprintf "ShowPreCapturedOverlayAsync: Avalonia position set to %A" this.Position)

                    let handle = this.TryGetPlatformHandle()
                    if not (isNull handle) then
                        PlatformRuntime.current().OverlayPositioner.ApplyVirtualBounds(
                            handle.Handle,
                            handle.HandleDescriptor,
                            bounds,
                            physicalBounds
                        )
                    else
                        FShotLog.write "ShowPreCapturedOverlayAsync: no platform handle available"

                    // Bám kích thước ClientSize thực tế sau khi OS hoàn tất định vị / DPI transition.
                    this.SyncCanvasToClientSize()
                )

            let! _ = uiTask.GetTask() |> Async.AwaitTask
            ()
        }

    /// Mở cửa sổ phủ vùng chụp và chụp ảnh nền thực tế.
    /// Nếu `CaptureBounds` được đặt, chỉ phủ và chụp màn hình đó; ngược lại phủ toàn Virtual Screen.
    member this.ShowOverlayAsync() =
        async {
            FShotLog.write "ShowOverlayAsync starting: capturing screen before showing window..."

            let targetBounds =
                match targetScreen with
                | Some s -> s.VirtualBounds
                | None ->
                    match captureBounds with
                    | Some b -> b
                    | None -> PlatformRuntime.current().Screens.GetVirtualScreenBounds()

            let captureService = PlatformRuntime.current().Capture

            let resolvedScreenOpt =
                match targetScreen with
                | Some s -> Some s
                | None ->
                    match captureBounds with
                    | Some _ ->
                        PlatformRuntime.current().Screens.GetScreens()
                        |> List.tryFind (fun s ->
                            abs(s.VirtualBounds.X - targetBounds.X) < 0.001 &&
                            abs(s.VirtualBounds.Y - targetBounds.Y) < 0.001)
                    | None -> None

            // 1. Chụp màn hình thật TRƯỚC KHI hiển thị cửa sổ overlay để có ảnh sạch.
            let! captureResultOpt =
                match resolvedScreenOpt with
                | Some s -> captureService.CaptureScreenAsync s.Index
                | None -> captureService.CaptureVirtualScreenAsync()

            match captureResultOpt with
            | Error CaptureError.UserCancelled ->
                FShotLog.write "ShowOverlayAsync: capture cancelled by user; aborting overlay gracefully"
            | Error err ->
                FShotLog.write (sprintf "Screen capture failed completely: %A" err)
            | Ok captureResult ->
                FShotLog.write (sprintf "Screen capture ready: %dx%d pixels" captureResult.Width captureResult.Height)

                match resolvedScreenOpt with
                | Some screen ->
                    do! this.ShowPreCapturedOverlayAsync(screen, captureResult)
                | None ->
                    let fallbackScreen: ScreenInfo =
                        {
                          Index = captureResult.ScreenIndex
                          Name = "VirtualScreen"
                          IsPrimary = true
                          VirtualBounds = targetBounds
                          PhysicalBounds = ScreenInfo.ComputePhysicalBounds targetBounds captureResult.ScaleFactor
                          ScaleFactor = captureResult.ScaleFactor
                        }
                    do! this.ShowPreCapturedOverlayAsync(fallbackScreen, captureResult)
        }

    /// Lấy FPS hiện tại từ canvas.
    member this.CurrentFps =
        canvas |> Option.map (fun c -> c.CurrentFps) |> Option.defaultValue 0.0

    /// Lấy thời gian render frame gần nhất (ms).
    member this.LastFrameTimeMs =
        canvas |> Option.map (fun c -> c.LastFrameTimeMs) |> Option.defaultValue 0.0

    /// Lấy thời gian render frame trung bình (ms).
    member this.AverageFrameTimeMs =
        canvas |> Option.map (fun c -> c.AverageFrameTimeMs) |> Option.defaultValue 0.0

    /// Lấy vùng chọn hiện tại.
    member this.SelectionBounds =
        canvas |> Option.map (fun c -> c.Selection.Bounds) |> Option.defaultValue { X = 0.0; Y = 0.0; Width = 0.0; Height = 0.0 }
