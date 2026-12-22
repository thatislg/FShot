namespace FShot.Platform.MacOS.Hotkeys

open System
open System.Collections.Generic
open FShot.Core.Domain
open FShot.Platform.Abstractions.Hotkeys
open FShot.Platform.MacOS

/// Bảng ánh xạ tường minh giữa `Abstractions` (`KeyModifiers`, `LogicalHotkeyKey`)
/// và mã phím Carbon (`cmdKey`/`shiftKey`/`optionKey`/`controlKey`, `kVK_*`).
/// Xem tài liệu 03_01_GlobalHotkeysStrategy.md, mục 2–3.
module MacHotkeyMapping =

    /// Phím tắt mặc định an toàn trên macOS (tránh xung đột `Cmd+Shift+3/4/5`).
    [<Literal>]
    let DefaultMacCaptureGuiHotkey = "Cmd+Shift+X"

    /// Cờ modifier Carbon (`HIToolbox/Events.h`).
    [<Literal>]
    let CmdKey = 0x0100u

    [<Literal>]
    let ShiftKey = 0x0200u

    [<Literal>]
    let OptionKey = 0x0800u

    [<Literal>]
    let ControlKey = 0x1000u

    /// Ánh xạ `KeyModifiers` sang cờ modifier Carbon.
    let toCarbonModifiers (modifiers: KeyModifiers) : uint32 =
        let mutable result = 0u
        if modifiers.HasFlag(KeyModifiers.Meta) then result <- result ||| CmdKey
        if modifiers.HasFlag(KeyModifiers.Shift) then result <- result ||| ShiftKey
        if modifiers.HasFlag(KeyModifiers.Alt) then result <- result ||| OptionKey
        if modifiers.HasFlag(KeyModifiers.Ctrl) then result <- result ||| ControlKey
        result

    /// Bảng tra tường minh `LogicalHotkeyKey` → Carbon virtual keycode (`kVK_*`).
    /// Lưu ý: mã `kVK_ANSI_*` không liên tiếp theo thứ tự bảng chữ cái.
    let tryToCarbonKeyCode (key: LogicalHotkeyKey) : Result<uint32, string> =
        match key with
        | Letter c ->
            match Char.ToUpperInvariant(c) with
            | 'A' -> Ok 0x00u
            | 'S' -> Ok 0x01u
            | 'D' -> Ok 0x02u
            | 'F' -> Ok 0x03u
            | 'H' -> Ok 0x04u
            | 'G' -> Ok 0x05u
            | 'Z' -> Ok 0x06u
            | 'X' -> Ok 0x07u
            | 'C' -> Ok 0x08u
            | 'V' -> Ok 0x09u
            | 'B' -> Ok 0x0Bu
            | 'Q' -> Ok 0x0Cu
            | 'W' -> Ok 0x0Du
            | 'E' -> Ok 0x0Eu
            | 'R' -> Ok 0x0Fu
            | 'Y' -> Ok 0x10u
            | 'T' -> Ok 0x11u
            | 'O' -> Ok 0x1Fu
            | 'U' -> Ok 0x20u
            | 'I' -> Ok 0x22u
            | 'P' -> Ok 0x23u
            | 'L' -> Ok 0x25u
            | 'J' -> Ok 0x26u
            | 'K' -> Ok 0x28u
            | 'N' -> Ok 0x2Du
            | 'M' -> Ok 0x2Eu
            | other -> Error(sprintf "Unsupported letter key '%c' on macOS Carbon backend." other)
        | Digit d ->
            match d with
            | 1 -> Ok 0x12u
            | 2 -> Ok 0x13u
            | 3 -> Ok 0x14u
            | 4 -> Ok 0x15u
            | 6 -> Ok 0x16u
            | 5 -> Ok 0x17u
            | 9 -> Ok 0x19u
            | 7 -> Ok 0x1Au
            | 8 -> Ok 0x1Cu
            | 0 -> Ok 0x1Du
            | other -> Error(sprintf "Unsupported digit key '%d' on macOS Carbon backend." other)
        | Function n ->
            match n with
            | 1 -> Ok 0x7Au
            | 2 -> Ok 0x78u
            | 3 -> Ok 0x63u
            | 4 -> Ok 0x76u
            | 5 -> Ok 0x60u
            | 6 -> Ok 0x61u
            | 7 -> Ok 0x62u
            | 8 -> Ok 0x64u
            | 9 -> Ok 0x65u
            | 10 -> Ok 0x6Du
            | 11 -> Ok 0x67u
            | 12 -> Ok 0x6Fu
            | 13 -> Ok 0x69u
            | 14 -> Ok 0x6Bu
            | 15 -> Ok 0x71u
            | 16 -> Ok 0x6Au
            | 17 -> Ok 0x40u
            | 18 -> Ok 0x4Fu
            | 19 -> Ok 0x50u
            | 20 -> Ok 0x5Au
            | other -> Error(sprintf "Function key F%d is not supported on macOS Carbon backend." other)
        | Space -> Ok 0x31u
        | Enter -> Ok 0x24u
        | Escape -> Ok 0x35u
        | Tab -> Ok 0x30u
        | Backspace -> Ok 0x33u
        | Delete -> Ok 0x75u
        | Home -> Ok 0x73u
        | End -> Ok 0x77u
        | PageUp -> Ok 0x74u
        | PageDown -> Ok 0x79u
        | ArrowLeft -> Ok 0x7Bu
        | ArrowRight -> Ok 0x7Cu
        | ArrowDown -> Ok 0x7Du
        | ArrowUp -> Ok 0x7Eu
        | PrintScreen -> Error "PrintScreen is not available on standard macOS keyboards."
        | Pause -> Error "Pause key is not available on standard macOS keyboards."
        | Insert -> Error "Insert key is not available on standard macOS keyboards."

    /// Định dạng chuỗi thân thiện kiểu macOS (`Cmd`/`Option`/`Control`/`Shift`) để báo lỗi.
    let formatBinding (parsed: ParsedHotkey) : string =
        let parts = ResizeArray<string>()
        if parsed.Modifiers.HasFlag(KeyModifiers.Ctrl) then parts.Add("Control")
        if parsed.Modifiers.HasFlag(KeyModifiers.Alt) then parts.Add("Option")
        if parsed.Modifiers.HasFlag(KeyModifiers.Shift) then parts.Add("Shift")
        if parsed.Modifiers.HasFlag(KeyModifiers.Meta) then parts.Add("Cmd")

        let keyName =
            match parsed.Key with
            | Letter c -> string (Char.ToUpperInvariant(c))
            | Digit d -> string d
            | Function n -> sprintf "F%d" n
            | PrintScreen -> "PrintScreen"
            | other -> sprintf "%A" other

        parts.Add(keyName)
        String.Join("+", parts)

    /// So sánh hai danh sách binding để bỏ qua unregister/register lại khi không thay đổi.
    let bindingsEqual (left: HotkeyBinding list) (right: HotkeyBinding list) : bool =
        left = right

/// Dịch vụ phím tắt toàn cục trên macOS sử dụng Carbon `RegisterEventHotKey`
/// (không yêu cầu quyền Accessibility).
/// Xem tài liệu 03_01_GlobalHotkeysStrategy.md.
type MacGlobalHotkeyService
    (
        ?install: (uint32 -> unit) -> bool,
        ?register: uint32 -> uint32 -> uint32 -> int * nativeint,
        ?unregister: nativeint -> unit,
        ?uninstall: unit -> unit,
        ?hasGuiSession: unit -> bool
    ) =

    let runInstall = defaultArg install MacNative.hotkeyInstall
    let runRegister = defaultArg register MacNative.hotkeyRegister
    let runUnregister = defaultArg unregister MacNative.hotkeyUnregister
    let runUninstall = defaultArg uninstall MacNative.hotkeyUninstall
    let checkGuiSession = defaultArg hasGuiSession MacNative.hasGuiSession

    let gate = obj ()
    let registered = Dictionary<uint32, nativeint * HotkeyAction>()
    let mutable activeBindings: HotkeyBinding list option = None
    let mutable lastStatus: HotkeyRegistrationStatus = HotkeyRegistrationStatus.Registered
    let mutable callback: (HotkeyAction -> unit) option = None
    let mutable installed = false
    let mutable nextId = 1u
    let mutable disposed = false

    let clearRegisteredLocked () =
        for kvp in registered do
            let hotKeyRef, _ = kvp.Value
            runUnregister hotKeyRef

        registered.Clear()

    let handleNativeTrigger (hotkeyId: uint32) =
        let actionOpt, cbOpt =
            lock gate (fun () ->
                match registered.TryGetValue(hotkeyId) with
                | true, (_, action) -> Some action, callback
                | false, _ -> None, None)

        match actionOpt, cbOpt with
        | Some action, Some cb -> cb action
        | _ -> ()

    let applyBindingsLocked (bindings: HotkeyBinding list) : HotkeyRegistrationStatus =
        clearRegisteredLocked ()

        let failed = ResizeArray<HotkeyAction * string * string>()

        for b in bindings do
            let display = MacHotkeyMapping.formatBinding b.Parsed
            match MacHotkeyMapping.tryToCarbonKeyCode b.Parsed.Key with
            | Error reason ->
                failed.Add((b.Action, display, reason))
            | Ok keyCode ->
                let mods = MacHotkeyMapping.toCarbonModifiers b.Parsed.Modifiers
                let id = nextId
                nextId <- nextId + 1u
                let osStatus, hotKeyRef = runRegister id keyCode mods
                if osStatus = 0 && hotKeyRef <> 0n then
                    registered.[id] <- (hotKeyRef, b.Action)
                else
                    failed.Add(
                        (b.Action,
                         display,
                         sprintf "RegisterEventHotKey failed with OSStatus %d." osStatus)
                    )

        activeBindings <- Some bindings

        let status =
            if failed.Count = 0 then
                HotkeyRegistrationStatus.Registered
            else
                HotkeyRegistrationStatus.PartiallyRegistered(failed |> Seq.toList)

        lastStatus <- status
        status

    interface IGlobalHotkeyService with
        member _.Start(bindings, onTriggered) =
            lock gate (fun () ->
                if disposed then
                    HotkeyRegistrationStatus.UnsupportedByEnvironment "MacGlobalHotkeyService has been disposed."
                elif not (checkGuiSession ()) then
                    HotkeyRegistrationStatus.UnsupportedByEnvironment "No macOS GUI session available."
                else
                    callback <- Some onTriggered
                    if not installed then
                        if not (runInstall handleNativeTrigger) then
                            lastStatus <-
                                HotkeyRegistrationStatus.UnsupportedByEnvironment
                                    "Failed to install Carbon event handler."
                            lastStatus
                        else
                            installed <- true
                            applyBindingsLocked bindings
                    else
                        match activeBindings with
                        | Some current when MacHotkeyMapping.bindingsEqual current bindings ->
                            lastStatus
                        | _ ->
                            applyBindingsLocked bindings)

        member _.UpdateBindings(bindings) =
            lock gate (fun () ->
                if disposed then
                    HotkeyRegistrationStatus.UnsupportedByEnvironment "MacGlobalHotkeyService has been disposed."
                elif not (checkGuiSession ()) then
                    HotkeyRegistrationStatus.UnsupportedByEnvironment "No macOS GUI session available."
                else
                    match activeBindings with
                    | Some current when MacHotkeyMapping.bindingsEqual current bindings ->
                        // Bỏ qua unregister/register lại nếu binding không thay đổi.
                        lastStatus
                    | _ ->
                        if not installed then
                            if not (runInstall handleNativeTrigger) then
                                lastStatus <-
                                    HotkeyRegistrationStatus.UnsupportedByEnvironment
                                        "Failed to install Carbon event handler."
                                lastStatus
                            else
                                installed <- true
                                applyBindingsLocked bindings
                        else
                            applyBindingsLocked bindings)

        member _.Stop() =
            lock gate (fun () ->
                clearRegisteredLocked ()
                activeBindings <- None
                if installed then
                    runUninstall ()
                    installed <- false
                callback <- None)

        member this.Dispose() =
            lock gate (fun () ->
                if not disposed then
                    disposed <- true
                    (this :> IGlobalHotkeyService).Stop())
