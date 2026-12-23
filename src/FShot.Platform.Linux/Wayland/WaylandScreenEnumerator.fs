namespace FShot.Platform.Linux.Wayland

open System
open Avalonia
open Avalonia.Controls
open Avalonia.Controls.ApplicationLifetimes
open Avalonia.Platform
open Avalonia.Threading
open FShot.Core.Geometry
open FShot.Platform.Abstractions.Screen
open FShot.Platform.Linux.X11

/// Bản chụp thông tin màn hình trung gian (thuần dữ liệu) trích xuất từ `Avalonia.Platform.Screen`.
/// Tách riêng để unit-test toàn bộ logic quy đổi DPI/bounds mà không cần khởi chạy compositor thật.
type AvaloniaScreenSnapshot =
    {
      DisplayName: string
      BoundsX: int
      BoundsY: int
      BoundsWidth: int
      BoundsHeight: int
      Scaling: float
      IsPrimary: bool
    }

/// Liệt kê màn hình trên phiên Wayland sử dụng 100% Public API của Avalonia 12 (`WindowBase.Screens`),
/// kèm tầng fallback `X11ScreenEnumerator` (XWayland `$DISPLAY`) cho chế độ Headless CLI khi Avalonia chưa khởi tạo.
/// Xem tài liệu 06_02_WaylandCaptureAndScreenMapping.md và báo cáo 03_05_Issue_WaylandScreenEnumerator_FS0039.md.
type WaylandScreenEnumerator(?queryAvaloniaScreens: unit -> AvaloniaScreenSnapshot list, ?fallbackEnumerator: IScreenEnumerator option) =

    // Cửa sổ probe ẩn (không bao giờ gọi Show()), chỉ khởi tạo tối đa 1 lần trên UI thread
    // khi daemon đang chạy nền ở System Tray mà chưa mở bất kỳ Window nào trong `desktop.Windows`.
    let mutable probeWindow: Window option = None

    let extractFromScreens (screens: Screens) : AvaloniaScreenSnapshot list =
        if isNull (box screens) then
            []
        else
            screens.All
            |> Seq.map (fun (s: Screen) ->
                let b = s.Bounds
                {
                  DisplayName = if isNull s.DisplayName then "" else s.DisplayName
                  BoundsX = b.X
                  BoundsY = b.Y
                  BoundsWidth = b.Width
                  BoundsHeight = b.Height
                  Scaling = if s.Scaling > 0.0 then s.Scaling else 1.0
                  IsPrimary = s.IsPrimary
                })
            |> Seq.toList

    let queryOnUiThread (app: Application) : AvaloniaScreenSnapshot list =
        try
            let existingWindowOpt =
                match app.ApplicationLifetime with
                | :? IClassicDesktopStyleApplicationLifetime as desktop ->
                    if not (isNull desktop.MainWindow) then
                        Some desktop.MainWindow
                    else
                        desktop.Windows |> Seq.tryHead
                | _ -> None

            match existingWindowOpt with
            | Some w -> extractFromScreens w.Screens
            | None ->
                let probe =
                    match probeWindow with
                    | Some p -> p
                    | None ->
                        let p = new Window()
                        probeWindow <- Some p
                        p
                extractFromScreens probe.Screens
        with _ ->
            []

    let defaultQueryAvalonia () : AvaloniaScreenSnapshot list =
        try
            let app = Application.Current
            if isNull app then
                []
            elif Dispatcher.UIThread.CheckAccess() then
                queryOnUiThread app
            else
                Dispatcher.UIThread.Invoke<AvaloniaScreenSnapshot list>(Func<AvaloniaScreenSnapshot list>(fun () -> queryOnUiThread app))
        with _ ->
            []

    let defaultFallback : IScreenEnumerator option =
        let display = Environment.GetEnvironmentVariable("DISPLAY")
        if String.IsNullOrWhiteSpace display then
            None
        else
            Some (X11ScreenEnumerator() :> IScreenEnumerator)

    let queryScreens = defaultArg queryAvaloniaScreens defaultQueryAvalonia
    let fallbackOpt = defaultArg fallbackEnumerator defaultFallback

    let toScreenInfo (index: int) (snap: AvaloniaScreenSnapshot) : ScreenInfo =
        let scale = if snap.Scaling > 0.0 then snap.Scaling else 1.0
        let physBounds =
            {
              X = float snap.BoundsX
              Y = float snap.BoundsY
              Width = float snap.BoundsWidth
              Height = float snap.BoundsHeight
            }
        {
          Index = index
          Name =
            if String.IsNullOrWhiteSpace snap.DisplayName then
                sprintf "Monitor %d" (index + 1)
            else
                snap.DisplayName
          IsPrimary = snap.IsPrimary
          VirtualBounds =
            {
              X = physBounds.X / scale
              Y = physBounds.Y / scale
              Width = physBounds.Width / scale
              Height = physBounds.Height / scale
            }
          PhysicalBounds = physBounds
          ScaleFactor = ScaleFactor.Create scale
        }

    let enumerate () : ScreenInfo list =
        let avaloniaSnaps =
            try queryScreens ()
            with _ -> []

        if not (List.isEmpty avaloniaSnaps) then
            avaloniaSnaps |> List.mapi toScreenInfo
        else
            match fallbackOpt with
            | Some fb ->
                try fb.GetScreens()
                with _ -> []
            | None -> []

    interface IScreenEnumerator with
        member _.GetScreens() = enumerate ()

        member _.GetVirtualScreenBounds() =
            WaylandScreenSliceMapper.computeTotalBounds (enumerate ())

        member _.TryGetScreenAtCursor() =
            let screens = enumerate ()
            if List.isEmpty screens then
                None
            else
                // Nếu có fallback XWayland, thử xác định vị trí con trỏ rồi khớp sang màn hình tương ứng;
                // ngược lại ưu tiên màn hình IsPrimary và cuối cùng là màn hình đầu tiên (tránh None khi Wayland không đặt Primary).
                let fromCursorOpt =
                    match fallbackOpt with
                    | Some fb ->
                        try
                            fb.TryGetScreenAtCursor()
                            |> Option.bind (fun x11Screen ->
                                screens
                                |> List.tryFind (fun s ->
                                    s.Name = x11Screen.Name || s.Index = x11Screen.Index))
                        with _ -> None
                    | None -> None

                fromCursorOpt
                |> Option.orElseWith (fun () -> screens |> List.tryFind (fun s -> s.IsPrimary))
                |> Option.orElseWith (fun () -> List.tryHead screens)
