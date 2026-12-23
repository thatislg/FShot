namespace FShot.Platform.Linux.X11

open System
open System.Runtime.InteropServices
open FShot.Core.Geometry
open FShot.Platform.Abstractions.Platform

module private NativeX11Overlay =
    [<DllImport("libX11.so.6")>]
    extern IntPtr XOpenDisplay(string displayName)

    [<DllImport("libX11.so.6")>]
    extern IntPtr XDefaultRootWindow(IntPtr display)

    [<DllImport("libX11.so.6")>]
    extern IntPtr XInternAtom(IntPtr display, string atomName, bool onlyIfExists)

    [<DllImport("libX11.so.6")>]
    extern int XChangeProperty(IntPtr display, IntPtr window, IntPtr property, IntPtr propType, int format, int mode, IntPtr data, int nelements)

    [<DllImport("libX11.so.6")>]
    extern int XSendEvent(IntPtr display, IntPtr window, bool propagate, IntPtr eventMask, IntPtr eventSend)

    [<DllImport("libX11.so.6")>]
    extern int XMoveResizeWindow(IntPtr display, IntPtr window, int x, int y, uint width, uint height)

    [<DllImport("libX11.so.6")>]
    extern int XRaiseWindow(IntPtr display, IntPtr window)

    [<DllImport("libX11.so.6")>]
    extern int XSetInputFocus(IntPtr display, IntPtr window, int revertTo, IntPtr time)

    [<DllImport("libX11.so.6")>]
    extern int XFlush(IntPtr display)

    [<DllImport("libX11.so.6")>]
    extern int XCloseDisplay(IntPtr display)

module private NativeXRandROverlay =
    [<DllImport("libXrandr.so.2")>]
    extern IntPtr XRRGetMonitors(IntPtr display, IntPtr window, bool getActive, int& nmonitors)

    [<DllImport("libXrandr.so.2")>]
    extern void XRRFreeMonitors(IntPtr monitors)

[<Struct; StructLayout(LayoutKind.Sequential)>]
type private XRRMonitorInfoOverlay =
    val Name: IntPtr
    val Primary: int
    val Automatic: int
    val NOutput: int
    val X: int
    val Y: int
    val Width: int
    val Height: int
    val MWidth: int
    val MHeight: int
    val Outputs: IntPtr

/// Struct `XClientMessageEvent` (64-bit / 32-bit theo `nativeint` của X11 C `long`).
[<Struct; StructLayout(LayoutKind.Sequential)>]
type private XClientMessageEvent =
    val mutable Type: int
    val mutable Serial: nativeint
    val mutable SendEvent: int
    val mutable Display: IntPtr
    val mutable Window: IntPtr
    val mutable MessageType: IntPtr
    val mutable Format: int
    val mutable Data0: nativeint
    val mutable Data1: nativeint
    val mutable Data2: nativeint
    val mutable Data3: nativeint
    val mutable Data4: nativeint

/// Định vị cửa sổ overlay trên X11: đặt EWMH atoms + `_NET_WM_FULLSCREEN_MONITORS` + `XMoveResizeWindow`
/// để phủ đè cả taskbar/panel trên đúng màn hình vật lý.
/// Xem tài liệu 05_02_X11HotkeysAndOverlay.md, mục 2.
type X11OverlayPositioner() =

    let xaAtom = 4n // XA_ATOM
    let xaCardinal = 6n // XA_CARDINAL
    let propModeReplace = 0
    let clientMessageType = 33
    let substructureRedirectMask = 1n <<< 20
    let substructureNotifyMask = 1n <<< 19

    let tryFindMonitorIndex (display: IntPtr) (root: IntPtr) (physBounds: Rect) : int option =
        let mutable count = 0
        let monitorsPtr = NativeXRandROverlay.XRRGetMonitors(display, root, true, &count)
        if monitorsPtr = IntPtr.Zero || count <= 0 then
            None
        else
            try
                let cx = physBounds.X + physBounds.Width / 2.0
                let cy = physBounds.Y + physBounds.Height / 2.0
                let structSize = Marshal.SizeOf<XRRMonitorInfoOverlay>()
                let mutable found: int option = None
                for i in 0 .. count - 1 do
                    if found.IsNone then
                        let info = Marshal.PtrToStructure<XRRMonitorInfoOverlay>(IntPtr.Add(monitorsPtr, i * structSize))
                        let left = float info.X
                        let top = float info.Y
                        let right = left + float info.Width
                        let bottom = top + float info.Height
                        if cx >= left && cx < right && cy >= top && cy < bottom then
                            found <- Some i
                found
            finally
                NativeXRandROverlay.XRRFreeMonitors(monitorsPtr)

    let sendFullscreenMonitors (display: IntPtr) (root: IntPtr) (window: IntPtr) (monitorIndex: int) =
        let atom = NativeX11Overlay.XInternAtom(display, "_NET_WM_FULLSCREEN_MONITORS", false)
        let k = nativeint monitorIndex
        let mutable ev = XClientMessageEvent()
        ev.Type <- clientMessageType
        ev.SendEvent <- 1
        ev.Display <- display
        ev.Window <- window
        ev.MessageType <- atom
        ev.Format <- 32
        ev.Data0 <- k // top
        ev.Data1 <- k // bottom
        ev.Data2 <- k // left
        ev.Data3 <- k // right
        ev.Data4 <- 1n // source indication: normal application

        // XEvent luôn có kích thước tối đa 24 * sizeof(long) (192 bytes trên 64-bit).
        let xEventSize = 24 * IntPtr.Size
        let ptr = Marshal.AllocHGlobal(xEventSize)
        try
            for offset in 0 .. xEventSize - 1 do
                Marshal.WriteByte(ptr, offset, 0uy)
            Marshal.StructureToPtr(ev, ptr, false)
            NativeX11Overlay.XSendEvent(
                display,
                root,
                false,
                substructureRedirectMask ||| substructureNotifyMask,
                ptr)
            |> ignore
        finally
            Marshal.FreeHGlobal(ptr)

    interface IOverlayWindowPositioner with
        member _.ApplyVirtualBounds(handle, _descriptor, _logicalBounds, physicalBounds) =
            if handle = 0n then
                ()
            else
                let display = NativeX11Overlay.XOpenDisplay(null)
                if display = IntPtr.Zero then
                    ()
                else
                    try
                        let root = NativeX11Overlay.XDefaultRootWindow(display)

                        // EWMH state: ABOVE + STAYS_ON_TOP + SKIP_TASKBAR + SKIP_PAGER.
                        let netWmState = NativeX11Overlay.XInternAtom(display, "_NET_WM_STATE", false)
                        let states =
                            [
                              "_NET_WM_STATE_ABOVE"
                              "_NET_WM_STATE_STAYS_ON_TOP"
                              "_NET_WM_STATE_SKIP_TASKBAR"
                              "_NET_WM_STATE_SKIP_PAGER"
                            ]
                            |> List.map (fun name -> NativeX11Overlay.XInternAtom(display, name, false))
                        let atomsPtr = Marshal.AllocHGlobal(states.Length * 4)
                        states |> List.iteri (fun i a -> Marshal.WriteInt32(atomsPtr, i * 4, int a))
                        NativeX11Overlay.XChangeProperty(display, handle, netWmState, xaAtom, 32, propModeReplace, atomsPtr, states.Length)
                        |> ignore
                        Marshal.FreeHGlobal(atomsPtr)

                        // Gợi ý compositor tắt hiệu ứng fade (overlay xuất hiện 0ms).
                        let bypass = NativeX11Overlay.XInternAtom(display, "_NET_WM_BYPASS_COMPOSITOR", false)
                        let bypassPtr = Marshal.AllocHGlobal(4)
                        Marshal.WriteInt32(bypassPtr, 1)
                        NativeX11Overlay.XChangeProperty(display, handle, bypass, xaCardinal, 32, propModeReplace, bypassPtr, 1)
                        |> ignore
                        Marshal.FreeHGlobal(bypassPtr)

                        // Gửi ClientMessage EWMH `_NET_WM_FULLSCREEN_MONITORS` = (k, k, k, k).
                        match tryFindMonitorIndex display root physicalBounds with
                        | Some k -> sendFullscreenMonitors display root handle k
                        | None -> ()

                        // Đặt geometry physical pixel + raise + focus.
                        let x = int (Math.Round physicalBounds.X)
                        let y = int (Math.Round physicalBounds.Y)
                        let w = uint32 (Math.Round physicalBounds.Width)
                        let h = uint32 (Math.Round physicalBounds.Height)
                        NativeX11Overlay.XMoveResizeWindow(display, handle, x, y, w, h) |> ignore
                        NativeX11Overlay.XRaiseWindow(display, handle) |> ignore
                        NativeX11Overlay.XSetInputFocus(display, handle, 2, IntPtr.Zero) |> ignore
                        NativeX11Overlay.XFlush(display) |> ignore
                    finally
                        NativeX11Overlay.XCloseDisplay(display) |> ignore
