namespace FShot.Platform.Win32

open System
open FShot.Core.Domain
open FShot.Platform.Abstractions.Hotkeys

/// Triển khai IGlobalHotkeyService cho Windows: ánh xạ LogicalHotkeyKey → Win32 Virtual-Key code.
/// Các kiểu Win32.Hotkeys được tham chiếu bằng full-qualified name để tránh đụng tên `HotkeyBinding`.
type Win32GlobalHotkeyService() =

    let mutable inner: FShot.Platform.Win32.Hotkeys.GlobalHotkeyService option = None

    let stopInternal () =
        inner |> Option.iter (fun s -> s.Dispose())
        inner <- None

    /// Ánh xạ KeyModifiers trung lập → cờ HotkeyModifiers Win32.
    let mapModifiers (m: KeyModifiers) : FShot.Platform.Win32.Hotkeys.HotkeyModifiers =
        let mutable flags = FShot.Platform.Win32.Hotkeys.HotkeyModifiers.None
        if (m &&& KeyModifiers.Ctrl) = KeyModifiers.Ctrl then
            flags <- flags ||| FShot.Platform.Win32.Hotkeys.HotkeyModifiers.Control
        if (m &&& KeyModifiers.Shift) = KeyModifiers.Shift then
            flags <- flags ||| FShot.Platform.Win32.Hotkeys.HotkeyModifiers.Shift
        if (m &&& KeyModifiers.Alt) = KeyModifiers.Alt then
            flags <- flags ||| FShot.Platform.Win32.Hotkeys.HotkeyModifiers.Alt
        if (m &&& KeyModifiers.Meta) = KeyModifiers.Meta then
            flags <- flags ||| FShot.Platform.Win32.Hotkeys.HotkeyModifiers.Win
        flags

    /// Ánh xạ LogicalHotkeyKey → Win32 Virtual-Key code.
    let mapKey (k: LogicalHotkeyKey) : uint32 option =
        match k with
        | LogicalHotkeyKey.PrintScreen -> Some 0x2Cu
        | LogicalHotkeyKey.Pause -> Some 0x13u
        | LogicalHotkeyKey.Insert -> Some 0x2Du
        | LogicalHotkeyKey.Delete -> Some 0x2Eu
        | LogicalHotkeyKey.Home -> Some 0x24u
        | LogicalHotkeyKey.End -> Some 0x23u
        | LogicalHotkeyKey.PageUp -> Some 0x21u
        | LogicalHotkeyKey.PageDown -> Some 0x22u
        | LogicalHotkeyKey.ArrowLeft -> Some 0x25u
        | LogicalHotkeyKey.ArrowRight -> Some 0x27u
        | LogicalHotkeyKey.ArrowUp -> Some 0x26u
        | LogicalHotkeyKey.ArrowDown -> Some 0x28u
        | LogicalHotkeyKey.Space -> Some 0x20u
        | LogicalHotkeyKey.Enter -> Some 0x0Du
        | LogicalHotkeyKey.Escape -> Some 0x1Bu
        | LogicalHotkeyKey.Tab -> Some 0x09u
        | LogicalHotkeyKey.Backspace -> Some 0x08u
        | LogicalHotkeyKey.Letter c -> Some(uint32 (0x41 + int c - int 'A'))
        | LogicalHotkeyKey.Digit n -> Some(uint32 (0x30 + n))
        | LogicalHotkeyKey.Function n -> Some(uint32 (0x70 + n - 1))

    let toWin32Binding (b: HotkeyBinding) : FShot.Platform.Win32.Hotkeys.HotkeyBinding option =
        match mapKey b.Parsed.Key with
        | Some vk ->
            Some {
                Action = b.Action
                Modifiers = mapModifiers b.Parsed.Modifiers
                VirtualKey = vk
            }
        | None -> None

    interface IGlobalHotkeyService with
        member this.Start(bindings, onTriggered) =
            // Vô hiệu hóa Windows 11 chuyển PrintScreen sang Snipping Tool (FR-SYS-020, FR-WIN-003).
            FShot.Platform.Win32.Hotkeys.SnippingTool.setPrintScreenRedirect false |> ignore

            let service = new FShot.Platform.Win32.Hotkeys.GlobalHotkeyService(onTriggered)
            inner <- Some service
            match service.Start() with
            | Ok () ->
                let win32Bindings = bindings |> List.choose toWin32Binding
                service.Rebind(win32Bindings) |> ignore
                HotkeyRegistrationStatus.Registered
            | Error err ->
                stopInternal ()
                HotkeyRegistrationStatus.UnsupportedByEnvironment err

        member this.UpdateBindings(bindings) =
            match inner with
            | Some service ->
                let win32Bindings = bindings |> List.choose toWin32Binding
                match service.Rebind(win32Bindings) with
                | Ok () -> HotkeyRegistrationStatus.Registered
                | Error err -> HotkeyRegistrationStatus.UnsupportedByEnvironment err
            | None ->
                HotkeyRegistrationStatus.UnsupportedByEnvironment "Global hotkey service not started"

        member this.Stop() = stopInternal ()

        member this.Dispose() = stopInternal ()
