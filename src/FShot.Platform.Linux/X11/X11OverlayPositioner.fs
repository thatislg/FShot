namespace FShot.Platform.Linux.X11

open System
open System.Runtime.InteropServices
open FShot.Core.Geometry
open FShot.Platform.Abstractions.Platform

module private NativeX11Overlay =
    [<DllImport("libX11.so.6")>]
    extern IntPtr XOpenDisplay(string displayName)

    [<DllImport("libX11.so.6")>]
    extern IntPtr XInternAtom(IntPtr display, string atomName, bool onlyIfExists)

    [<DllImport("libX11.so.6")>]
    extern int XChangeProperty(IntPtr display, IntPtr window, IntPtr property, IntPtr propType, int format, int mode, IntPtr data, int nelements)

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

/// Định vị cửa sổ overlay trên X11: đặt EWMH atoms + XMoveResizeWindow để phủ đè cả taskbar/panel.
/// Xem tài liệu 05_02_X11HotkeysAndOverlay.md, mục 2.
type X11OverlayPositioner() =

    let xaAtom = 4n // XA_ATOM
    let xaCardinal = 6n // XA_CARDINAL
    let propModeReplace = 0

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
