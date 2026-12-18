namespace FShot.Platform.Win32

open System
open System.Runtime.InteropServices
open FShot.Core.Geometry
open FShot.Platform.Abstractions.Platform

module private NativeOverlay =
    [<DllImport("user32.dll")>]
    extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags)

/// Triển khai IOverlayWindowPositioner cho Windows: dùng SetWindowPos để đặt vị trí physical pixel.
type Win32OverlayPositioner() =
    interface IOverlayWindowPositioner with
        member _.ApplyVirtualBounds(handle, _descriptor, _logicalBounds, physicalBounds) =
            if handle <> 0n then
                let x = int (Math.Round physicalBounds.X)
                let y = int (Math.Round physicalBounds.Y)
                let w = int (Math.Round physicalBounds.Width)
                let h = int (Math.Round physicalBounds.Height)
                // SWP_SHOWWINDOW | SWP_FRAMECHANGED (giống logic đã kiểm chứng ở Phase 1).
                let flags = 0x0040u ||| 0x0020u
                NativeOverlay.SetWindowPos(handle, 0n, x, y, w, h, flags) |> ignore
