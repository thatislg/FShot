namespace FShot.Platform.MacOS.Overlay

open System
open System.Threading
open FShot.Core.Domain
open FShot.Core.Geometry
open FShot.Platform.Abstractions.Platform
open FShot.Platform.MacOS
open FShot.Platform.MacOS.Screen

/// Chiến lược hiển thị overlay trên macOS dựa vào "Displays have separate Spaces".
type MacOverlayMode =
    /// Mở N cửa sổ fullscreen theo từng màn hình (mặc định khi `HasSeparateSpaces = true`).
    | PerMonitorFullscreen
    /// Mở 1 cửa sổ duy nhất phủ toàn bộ Virtual Desktop (khi `spans-displays = true`).
    | SingleVirtualDesktop

/// Kế hoạch định vị & focus cho 1 cửa sổ overlay trên macOS.
type MacOverlayWindowPlan =
    {
      ScreenIndex: int
      DisplayId: uint32
      LogicalBounds: Rect
      BottomLeftFrame: Rect
      ScaleFactor: ScaleFactor
      SafeAreaInsetTop: float
      IsFocused: bool
    }

/// Kết quả chụp song song đi kèm kế hoạch hiển thị cho từng cửa sổ overlay.
type MacOverlayPreparedWindow =
    {
      Plan: MacOverlayWindowPlan
      Capture: CaptureResult
    }

/// Quản lý vòng đời đóng đồng loạt tất cả N cửa sổ overlay khi xác nhận thao tác (Copy/Save/Pin/Esc).
type MacOverlaySession() =
    let closeActions = ResizeArray<unit -> unit>()
    let mutable closed = 0

    /// Đăng ký callback đóng của 1 cửa sổ overlay.
    member _.RegisterCloseAction(closeAction: unit -> unit) =
        if not (isNull (box closeAction)) then
            lock closeActions (fun () ->
                if Volatile.Read(&closed) = 0 then
                    closeActions.Add(closeAction))

    /// Đóng đồng loạt toàn bộ cửa sổ overlay (idempotent, an toàn khi gọi nhiều lần).
    member _.CloseAll() =
        if Interlocked.Exchange(&closed, 1) = 0 then
            let snapshot =
                lock closeActions (fun () ->
                    let arr = closeActions.ToArray()
                    closeActions.Clear()
                    arr)

            for action in snapshot do
                try
                    action ()
                with _ ->
                    ()

    /// Trạng thái session đã đóng hay chưa.
    member _.IsClosed: bool = Volatile.Read(&closed) = 1

/// Bộ điều phối Per-Monitor Fullscreen Overlay cho macOS.
/// Xem tài liệu 02_03_OverlaySpacesAndNotch.md, mục 1–2.
module MacOverlayPlanner =

    /// Chọn chế độ overlay từ cấu hình `HasSeparateSpaces`.
    let resolveMode (hasSeparateSpaces: bool) : MacOverlayMode =
        if hasSeparateSpaces then
            PerMonitorFullscreen
        else
            SingleVirtualDesktop

    /// Xây dựng danh sách kế hoạch mở cửa sổ overlay cho các màn hình đang bật.
    let buildPlans
        (hasSeparateSpaces: bool)
        (details: MacDisplayDetail list)
        (cursorPos: (float * float) option)
        : MacOverlayWindowPlan list =
        match details with
        | [] -> []
        | _ ->
            let primaryHeight =
                match details |> List.tryFind (fun d -> d.Info.IsPrimary) with
                | Some p -> p.Info.VirtualBounds.Height
                | None -> details.Head.Info.VirtualBounds.Height

            match resolveMode hasSeparateSpaces with
            | SingleVirtualDesktop ->
                let screenInfos = details |> List.map (fun d -> d.Info)
                let virtualBounds = MacCoordinateConversion.computeVirtualBounds screenInfos
                let maxScale =
                    details
                    |> List.map (fun d -> d.Info.ScaleFactor.Value)
                    |> List.max
                let maxNotch =
                    details
                    |> List.map (fun d -> d.SafeAreaInsetTop)
                    |> List.max

                [
                  {
                    ScreenIndex = -1
                    DisplayId = 0u
                    LogicalBounds = virtualBounds
                    BottomLeftFrame =
                        MacOverlayWindowHelpers.computeOverlayFrame primaryHeight virtualBounds
                    ScaleFactor = ScaleFactor.Create maxScale
                    SafeAreaInsetTop = maxNotch
                    IsFocused = true
                  }
                ]

            | PerMonitorFullscreen ->
                let rawPlans =
                    details
                    |> List.map (fun d ->
                        let focused =
                            match cursorPos with
                            | Some _ ->
                                MacOverlayWindowHelpers.shouldMakeKey cursorPos d.Info.VirtualBounds
                            | None -> d.Info.IsPrimary

                        {
                          ScreenIndex = d.Info.Index
                          DisplayId = d.DisplayId
                          LogicalBounds = d.Info.VirtualBounds
                          BottomLeftFrame =
                              MacOverlayWindowHelpers.computeOverlayFrame primaryHeight d.Info.VirtualBounds
                          ScaleFactor = d.Info.ScaleFactor
                          SafeAreaInsetTop = d.SafeAreaInsetTop
                          IsFocused = focused
                        })

                // Đảm bảo luôn có đúng 1 cửa sổ nhận focus để phím Esc ăn ngay.
                if rawPlans |> List.exists (fun p -> p.IsFocused) then
                    rawPlans
                else
                    rawPlans
                    |> List.mapi (fun i p -> { p with IsFocused = (i = 0) })

/// Điều phối chụp song song đa màn hình theo từng `MacOverlayWindowPlan` và áp `IOverlayWindowPositioner`.
type MacOverlayCoordinator
    (
        screens: MacScreenEnumerator,
        capture: ICaptureService,
        positioner: IOverlayWindowPositioner,
        ?hasSeparateSpaces: unit -> bool,
        ?getCursorPosition: unit -> (float * float) option
    ) =

    let checkSeparateSpaces = defaultArg hasSeparateSpaces MacNative.hasSeparateSpaces
    let readCursor = defaultArg getCursorPosition MacNative.getCursorPosition

    /// Chế độ overlay hiện tại.
    member _.CurrentMode: MacOverlayMode =
        MacOverlayPlanner.resolveMode (checkSeparateSpaces ())

    /// Tính kế hoạch cửa sổ overlay từ danh sách màn hình và vị trí con trỏ hiện tại.
    member _.BuildCurrentPlans() : MacOverlayWindowPlan list =
        MacOverlayPlanner.buildPlans
            (checkSeparateSpaces ())
            (screens.GetDisplayDetails())
            (readCursor ())

    /// Chụp song song đúng `CaptureResult` theo `backingScaleFactor` của từng cửa sổ trong kế hoạch.
    member _.PrepareWindowsAsync(plans: MacOverlayWindowPlan list)
        : Async<Result<MacOverlayPreparedWindow list, CaptureError>> =
        async {
            match plans with
            | [] -> return Error CaptureError.SurfaceIsEmpty
            | _ ->
                let! results =
                    plans
                    |> List.map (fun plan ->
                        async {
                            let! res =
                                if plan.ScreenIndex < 0 then
                                    capture.CaptureVirtualScreenAsync()
                                else
                                    capture.CaptureScreenAsync(plan.ScreenIndex)

                            return
                                res
                                |> Result.map (fun cap -> { Plan = plan; Capture = cap })
                        })
                    |> Async.Parallel

                let firstError =
                    results
                    |> Array.tryPick (function
                        | Error e -> Some e
                        | Ok _ -> None)

                match firstError with
                | Some err -> return Error err
                | None ->
                    return
                        results
                        |> Array.choose (function
                            | Ok item -> Some item
                            | Error _ -> None)
                        |> Array.toList
                        |> Ok
        }

    /// Áp cấu hình `NSWindow` (level, Spaces, Bottom-Left frame) cho một cửa sổ overlay.
    member _.ApplyPlan(handle: nativeint, descriptor: string, plan: MacOverlayWindowPlan) =
        let physW = Math.Round(plan.LogicalBounds.Width * plan.ScaleFactor.Value)
        let physH = Math.Round(plan.LogicalBounds.Height * plan.ScaleFactor.Value)
        let physicalBounds =
            {
              X = Math.Round(plan.LogicalBounds.X * plan.ScaleFactor.Value)
              Y = Math.Round(plan.LogicalBounds.Y * plan.ScaleFactor.Value)
              Width = physW
              Height = physH
            }

        positioner.ApplyVirtualBounds(handle, descriptor, plan.LogicalBounds, physicalBounds)
