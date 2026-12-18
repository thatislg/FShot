namespace FShot.Platform.Win32

open System.Runtime.InteropServices
open FShot.Core.Geometry
open FShot.Platform.Abstractions.Screen
open FShot.Platform.Win32.Screen

[<Struct; StructLayout(LayoutKind.Sequential)>]
type private Win32CursorPoint =
    val X: int
    val Y: int

module private NativeCursor =
    [<DllImport("user32.dll")>]
    extern bool GetCursorPos(Win32CursorPoint& lpPoint)

/// Triển khai IScreenEnumerator cho Windows (Win32), bọc module ScreenEnumeration.
type Win32ScreenEnumerator() =
    interface IScreenEnumerator with
        member _.GetScreens() = ScreenEnumeration.getScreens()

        member _.GetVirtualScreenBounds() = ScreenEnumeration.getVirtualScreenBounds()

        member _.TryGetScreenAtCursor() =
            let mutable pt = Unchecked.defaultof<Win32CursorPoint>
            if NativeCursor.GetCursorPos(&pt) then
                let point = { X = float pt.X; Y = float pt.Y }
                ScreenEnumeration.getScreenContainingPoint point
                |> Option.orElseWith (fun () -> ScreenEnumeration.getScreens() |> List.tryHead)
            else
                None
