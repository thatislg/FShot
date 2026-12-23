namespace FShot.Platform.Linux.X11

open System
open System.Runtime.InteropServices
open Avalonia
open Avalonia.Controls
open Avalonia.Controls.ApplicationLifetimes
open Avalonia.Platform
open Avalonia.Threading
open FShot.Core.Geometry
open FShot.Platform.Abstractions.Screen

/// Bản chụp scale/bounds từ Avalonia dùng để gán per-monitor DPI trên X11 khi GUI đang chạy.
type internal X11AvaloniaScreenHint =
    {
      DisplayName: string
      BoundsX: int
      BoundsY: int
      BoundsWidth: int
      BoundsHeight: int
      Scaling: float
    }

/// Hàm thuần khớp scale theo từng màn hình và tìm màn hình chứa con trỏ theo `PhysicalBounds`.
module X11ScreenMatching =

    let internal resolveScale
        (monitorName: string)
        (physBounds: Rect)
        (hints: X11AvaloniaScreenHint list)
        (fallback: ScaleFactor)
        : ScaleFactor =
        let byName =
            if String.IsNullOrWhiteSpace monitorName then
                None
            else
                hints
                |> List.tryFind (fun h ->
                    not (String.IsNullOrWhiteSpace h.DisplayName)
                    && String.Equals(h.DisplayName, monitorName, StringComparison.OrdinalIgnoreCase)
                    && h.Scaling > 0.0)

        let byBounds =
            hints
            |> List.tryFind (fun h ->
                h.Scaling > 0.0
                && abs (float h.BoundsX - physBounds.X) <= 2.0
                && abs (float h.BoundsY - physBounds.Y) <= 2.0
                && abs (float h.BoundsWidth - physBounds.Width) <= 2.0
                && abs (float h.BoundsHeight - physBounds.Height) <= 2.0)

        match byName |> Option.orElse byBounds with
        | Some h -> ScaleFactor.Create h.Scaling
        | None -> fallback

    /// Tìm màn hình chứa tọa độ con trỏ physical pixel; fallback về `IsPrimary` rồi màn hình đầu tiên.
    let findScreenAtPhysicalPoint (screens: ScreenInfo list) (point: Point) : ScreenInfo option =
        screens
        |> List.tryFind (fun s -> s.ContainsPhysical point)
        |> Option.orElseWith (fun () -> screens |> List.tryFind (fun s -> s.IsPrimary))
        |> Option.orElseWith (fun () -> List.tryHead screens)

/// P/Invoke libX11 / libXrandr (chỉ nạp khi DisplayServer = X11).
module private NativeX11 =
    [<DllImport("libX11.so.6")>]
    extern IntPtr XOpenDisplay(string displayName)

    [<DllImport("libX11.so.6")>]
    extern IntPtr XDefaultRootWindow(IntPtr display)

    [<DllImport("libX11.so.6")>]
    extern int XCloseDisplay(IntPtr display)

    [<DllImport("libX11.so.6")>]
    extern IntPtr XGetAtomName(IntPtr display, IntPtr atom)

    [<DllImport("libX11.so.6")>]
    extern IntPtr XResourceManagerString(IntPtr display)

    [<DllImport("libX11.so.6")>]
    extern int XQueryPointer(
        IntPtr display,
        IntPtr w,
        IntPtr& rootReturn,
        IntPtr& childReturn,
        int& rootXReturn,
        int& rootYReturn,
        int& winXReturn,
        int& winYReturn,
        uint32& maskReturn)

module private NativeXRandR =
    [<DllImport("libXrandr.so.2")>]
    extern IntPtr XRRGetMonitors(IntPtr display, IntPtr window, bool getActive, int& nmonitors)

    [<DllImport("libXrandr.so.2")>]
    extern void XRRFreeMonitors(IntPtr monitors)

/// Struct `XRRMonitorInfo` (RandR 1.5).
[<Struct; StructLayout(LayoutKind.Sequential)>]
type private XRRMonitorInfo =
    val Name: IntPtr // Atom
    val Primary: int // Bool
    val Automatic: int // Bool
    val NOutput: int
    val X: int
    val Y: int
    val Width: int
    val Height: int
    val MWidth: int
    val MHeight: int
    val Outputs: IntPtr // RROutput*

/// Liệt kê màn hình qua libXrandr (`XRRGetMonitors`, RandR 1.5).
/// Ưu tiên per-monitor `Scaling` từ `Avalonia.Window.Screens` khi GUI đang chạy,
/// fallback `GDK_SCALE` / `QT_SCALE_FACTOR` / `Xft.dpi` / `1.0`.
/// Xem tài liệu 05_01_X11ScreenAndCapture.md, mục 1.
type X11ScreenEnumerator() =

    let extractHints (screens: Screens) : X11AvaloniaScreenHint list =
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
                })
            |> Seq.toList

    let queryAvaloniaHints () : X11AvaloniaScreenHint list =
        try
            let app = Application.Current
            if isNull app then
                []
            else
                let read () =
                    try
                        match app.ApplicationLifetime with
                        | :? IClassicDesktopStyleApplicationLifetime as desktop ->
                            let winOpt =
                                if not (isNull desktop.MainWindow) then
                                    Some desktop.MainWindow
                                else
                                    desktop.Windows |> Seq.tryHead
                            match winOpt with
                            | Some w -> extractHints w.Screens
                            | None -> []
                        | _ -> []
                    with _ -> []

                if Dispatcher.UIThread.CheckAccess() then
                    read ()
                else
                    Dispatcher.UIThread.Invoke<X11AvaloniaScreenHint list>(Func<X11AvaloniaScreenHint list>(read))
        with _ ->
            []

    /// Đọc hệ số scale theo thứ tự ưu tiên: GDK_SCALE/QT_SCALE_FACTOR → Xft.dpi → 1.0.
    let detectScaleFactor (display: IntPtr) : ScaleFactor =
        let fromEnv () =
            [ "GDK_SCALE"; "QT_SCALE_FACTOR" ]
            |> List.tryPick (fun name ->
                match Environment.GetEnvironmentVariable(name) with
                | v when not (String.IsNullOrWhiteSpace v) ->
                    match Double.TryParse(v, Globalization.NumberStyles.Float, Globalization.CultureInfo.InvariantCulture) with
                    | true, s when s > 0.0 -> Some s
                    | _ -> None
                | _ -> None)

        let fromXftDpi () =
            try
                let res = NativeX11.XResourceManagerString(display)
                if res = IntPtr.Zero then None
                else
                    let str = Marshal.PtrToStringAnsi(res)
                    let marker = "Xft.dpi:"
                    let idx = str.IndexOf(marker, StringComparison.Ordinal)
                    if idx < 0 then None
                    else
                        let value = str.Substring(idx + marker.Length).Trim()
                        let num =
                            value.Split([| ' '; '\t'; '\n' |], StringSplitOptions.RemoveEmptyEntries)
                            |> Array.tryHead
                        match num |> Option.bind (fun n ->
                            match Double.TryParse(n, Globalization.NumberStyles.Float, Globalization.CultureInfo.InvariantCulture) with
                            | true, dpi when dpi > 0.0 -> Some(dpi / 96.0)
                            | _ -> None) with
                        | Some s -> Some s
                        | None -> None
            with _ -> None

        match fromEnv () with
        | Some s -> ScaleFactor.Create s
        | None ->
            match fromXftDpi () with
            | Some s -> ScaleFactor.Create s
            | None -> ScaleFactor.Create 1.0

    let enumerate () : ScreenInfo list =
        let display = NativeX11.XOpenDisplay(null)
        if display = IntPtr.Zero then
            []
        else
            try
                let root = NativeX11.XDefaultRootWindow(display)
                let mutable count = 0
                let monitorsPtr = NativeXRandR.XRRGetMonitors(display, root, true, &count)
                if monitorsPtr = IntPtr.Zero || count <= 0 then
                    []
                else
                    try
                        let fallbackScale = detectScaleFactor display
                        let avaloniaHints = queryAvaloniaHints ()
                        [
                            for i in 0 .. count - 1 do
                                let info =
                                    Marshal.PtrToStructure<XRRMonitorInfo>(IntPtr.Add(monitorsPtr, i * Marshal.SizeOf<XRRMonitorInfo>()))
                                let name =
                                    let atomName = NativeX11.XGetAtomName(display, info.Name)
                                    if atomName = IntPtr.Zero then sprintf "Monitor %d" (i + 1)
                                    else Marshal.PtrToStringAnsi(atomName)
                                let physBounds =
                                    {
                                      X = float info.X
                                      Y = float info.Y
                                      Width = float info.Width
                                      Height = float info.Height
                                    }
                                let scale = X11ScreenMatching.resolveScale name physBounds avaloniaHints fallbackScale
                                {
                                  Index = i
                                  Name = name
                                  IsPrimary = info.Primary <> 0
                                  VirtualBounds =
                                    {
                                      X = physBounds.X / scale.Value
                                      Y = physBounds.Y / scale.Value
                                      Width = physBounds.Width / scale.Value
                                      Height = physBounds.Height / scale.Value
                                    }
                                  PhysicalBounds = physBounds
                                  ScaleFactor = scale
                                }
                        ]
                    finally
                        NativeXRandR.XRRFreeMonitors(monitorsPtr)
            finally
                NativeX11.XCloseDisplay(display) |> ignore

    let tryQueryCursorPhysical () : Point option =
        let display = NativeX11.XOpenDisplay(null)
        if display = IntPtr.Zero then
            None
        else
            try
                let root = NativeX11.XDefaultRootWindow(display)
                let mutable rootRet = IntPtr.Zero
                let mutable childRet = IntPtr.Zero
                let mutable rootX = 0
                let mutable rootY = 0
                let mutable winX = 0
                let mutable winY = 0
                let mutable mask = 0u
                let ok =
                    NativeX11.XQueryPointer(
                        display,
                        root,
                        &rootRet,
                        &childRet,
                        &rootX,
                        &rootY,
                        &winX,
                        &winY,
                        &mask)
                if ok <> 0 then
                    Some { X = float rootX; Y = float rootY }
                else
                    None
            finally
                NativeX11.XCloseDisplay(display) |> ignore

    interface IScreenEnumerator with
        member _.GetScreens() = enumerate ()

        member _.GetVirtualScreenBounds() =
            let screens = enumerate ()
            if List.isEmpty screens then
                { X = 0.0; Y = 0.0; Width = 0.0; Height = 0.0 }
            else
                let left = screens |> List.minBy (fun s -> s.VirtualBounds.Left) |> fun s -> s.VirtualBounds.Left
                let top = screens |> List.minBy (fun s -> s.VirtualBounds.Top) |> fun s -> s.VirtualBounds.Top
                let right = screens |> List.maxBy (fun s -> s.VirtualBounds.Right) |> fun s -> s.VirtualBounds.Right
                let bottom = screens |> List.maxBy (fun s -> s.VirtualBounds.Bottom) |> fun s -> s.VirtualBounds.Bottom
                {
                  X = left
                  Y = top
                  Width = right - left
                  Height = bottom - top
                }

        member _.TryGetScreenAtCursor() =
            let screens = enumerate ()
            if List.isEmpty screens then
                None
            else
                match tryQueryCursorPhysical () with
                | Some pt -> X11ScreenMatching.findScreenAtPhysicalPoint screens pt
                | None ->
                    screens
                    |> List.tryFind (fun s -> s.IsPrimary)
                    |> Option.orElseWith (fun () -> List.tryHead screens)
