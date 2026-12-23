namespace FShot.Platform.Linux.X11

open System
open System.Runtime.InteropServices
open FShot.Core.Geometry
open FShot.Platform.Abstractions.Screen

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
/// Xem tài liệu 05_01_X11ScreenAndCapture.md, mục 1.
type X11ScreenEnumerator() =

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
                    let scale = detectScaleFactor display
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
            // TODO: XQueryPointer để xác định màn hình chứa con trỏ.
            enumerate () |> List.tryFind (fun s -> s.IsPrimary)
