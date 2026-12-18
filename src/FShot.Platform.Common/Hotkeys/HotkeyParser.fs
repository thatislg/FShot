namespace FShot.Platform.Common.Hotkeys

open System
open FShot.Platform.Abstractions.Hotkeys
open FShot.Platform.Abstractions.Platform

/// Bộ phân giải phím tắt trung lập (đa nền tảng).
/// Chuỗi cấu hình `string` ⟷ `ParsedHotkey` (KeyModifiers + LogicalHotkeyKey).
/// Xem tài liệu 02_03_SharedServices.md, mục 1.
[<RequireQualifiedAccess>]
module HotkeyParser =

    let private modifierAliases : (string * KeyModifiers) list =
        [
          "win", KeyModifiers.Meta
          "windows", KeyModifiers.Meta
          "super", KeyModifiers.Meta
          "meta", KeyModifiers.Meta
          "cmd", KeyModifiers.Meta
          "ctrl", KeyModifiers.Ctrl
          "control", KeyModifiers.Ctrl
          "alt", KeyModifiers.Alt
          "shift", KeyModifiers.Shift
        ]

    let private specialKeys : (string * LogicalHotkeyKey) list =
        [
          "printscreen", LogicalHotkeyKey.PrintScreen
          "prtsc", LogicalHotkeyKey.PrintScreen
          "printscr", LogicalHotkeyKey.PrintScreen
          "pause", LogicalHotkeyKey.Pause
          "break", LogicalHotkeyKey.Pause
          "insert", LogicalHotkeyKey.Insert
          "ins", LogicalHotkeyKey.Insert
          "delete", LogicalHotkeyKey.Delete
          "del", LogicalHotkeyKey.Delete
          "home", LogicalHotkeyKey.Home
          "end", LogicalHotkeyKey.End
          "pageup", LogicalHotkeyKey.PageUp
          "pagedown", LogicalHotkeyKey.PageDown
          "left", LogicalHotkeyKey.ArrowLeft
          "right", LogicalHotkeyKey.ArrowRight
          "up", LogicalHotkeyKey.ArrowUp
          "down", LogicalHotkeyKey.ArrowDown
          "space", LogicalHotkeyKey.Space
          "enter", LogicalHotkeyKey.Enter
          "return", LogicalHotkeyKey.Enter
          "escape", LogicalHotkeyKey.Escape
          "esc", LogicalHotkeyKey.Escape
          "tab", LogicalHotkeyKey.Tab
          "backspace", LogicalHotkeyKey.Backspace
        ]

    let private tryFindSpecial (token: string) : LogicalHotkeyKey option =
        specialKeys
        |> List.tryPick (fun (name, key) ->
            if String.Equals(name, token, StringComparison.OrdinalIgnoreCase) then Some key else None)

    /// Phân giải một token thành LogicalHotkeyKey (chữ cái, chữ số, phím chức năng, phím đặc biệt).
    let private tryParseKey (token: string) : LogicalHotkeyKey option =
        if token.Length = 1 then
            let c = Char.ToUpperInvariant token[0]
            if c >= 'A' && c <= 'Z' then Some(LogicalHotkeyKey.Letter c)
            elif c >= '0' && c <= '9' then Some(LogicalHotkeyKey.Digit(int c - int '0'))
            else tryFindSpecial token
        elif token.Length > 1 && (token[0] = 'F' || token[0] = 'f') then
            match Int32.TryParse(token.Substring(1)) with
            | true, n when n >= 1 && n <= 24 -> Some(LogicalHotkeyKey.Function n)
            | _ -> tryFindSpecial token
        else
            tryFindSpecial token

    let private tryParseModifier (token: string) : KeyModifiers option =
        modifierAliases
        |> List.tryPick (fun (name, m) ->
            if String.Equals(name, token, StringComparison.OrdinalIgnoreCase) then Some m else None)

    /// Parse chuỗi phím nóng (vd "PrintScreen", "Super+Shift+X", "Ctrl+Alt+S", "F11").
    let parse (input: string) : Result<ParsedHotkey, string> =
        if String.IsNullOrWhiteSpace input then
            Error "Hotkey is empty"
        else
            let tokens =
                input.Split([| '+' |], StringSplitOptions.RemoveEmptyEntries)
                |> Array.map (fun t -> t.Trim())
                |> Array.filter (fun t -> t.Length > 0)
                |> Array.toList

            if List.isEmpty tokens then
                Error "Hotkey is empty"
            else
                let modifiers, keys =
                    List.fold (fun (mods, keys) token ->
                        match tryParseModifier token with
                        | Some m -> (mods ||| m, keys)
                        | None -> (mods, keys @ [ token ])) (KeyModifiers.None, []) tokens

                match keys with
                | [ key ] ->
                    match tryParseKey key with
                    | Some k -> Ok { Modifiers = modifiers; Key = k }
                    | None -> Error(sprintf "Unknown key: '%s'" key)
                | [] -> Error "Hotkey must include a key (e.g. PrintScreen, X, F11)"
                | _ -> Error(sprintf "Multiple keys specified: %s" (String.concat "+" keys))

    /// Tên hiển thị chuẩn của LogicalHotkeyKey.
    let keyName (key: LogicalHotkeyKey) : string =
        match key with
        | LogicalHotkeyKey.PrintScreen -> "PrintScreen"
        | LogicalHotkeyKey.Pause -> "Pause"
        | LogicalHotkeyKey.Insert -> "Insert"
        | LogicalHotkeyKey.Delete -> "Delete"
        | LogicalHotkeyKey.Home -> "Home"
        | LogicalHotkeyKey.End -> "End"
        | LogicalHotkeyKey.PageUp -> "PageUp"
        | LogicalHotkeyKey.PageDown -> "PageDown"
        | LogicalHotkeyKey.ArrowLeft -> "Left"
        | LogicalHotkeyKey.ArrowRight -> "Right"
        | LogicalHotkeyKey.ArrowUp -> "Up"
        | LogicalHotkeyKey.ArrowDown -> "Down"
        | LogicalHotkeyKey.Space -> "Space"
        | LogicalHotkeyKey.Enter -> "Enter"
        | LogicalHotkeyKey.Escape -> "Escape"
        | LogicalHotkeyKey.Tab -> "Tab"
        | LogicalHotkeyKey.Backspace -> "Backspace"
        | LogicalHotkeyKey.Letter c -> string c
        | LogicalHotkeyKey.Digit n -> string n
        | LogicalHotkeyKey.Function n -> sprintf "F%d" n

    /// Nhãn hiển thị của phím Meta theo OS ("Win" / "Super" / "Cmd").
    let metaLabel (os: OsKind) : string =
        match os with
        | OsKind.Windows -> "Win"
        | OsKind.Linux -> "Super"
        | OsKind.MacOS -> "Cmd"

    /// Format ParsedHotkey thành chuỗi thân thiện. Thứ tự chuẩn: Meta, Ctrl, Alt, Shift.
    let format (hotkey: ParsedHotkey) (os: OsKind) : string =
        let parts = ResizeArray<string>()
        if (hotkey.Modifiers &&& KeyModifiers.Meta) = KeyModifiers.Meta then parts.Add(metaLabel os)
        if (hotkey.Modifiers &&& KeyModifiers.Ctrl) = KeyModifiers.Ctrl then parts.Add "Ctrl"
        if (hotkey.Modifiers &&& KeyModifiers.Alt) = KeyModifiers.Alt then parts.Add "Alt"
        if (hotkey.Modifiers &&& KeyModifiers.Shift) = KeyModifiers.Shift then parts.Add "Shift"
        parts.Add(keyName hotkey.Key)
        String.Join("+", parts)

    /// Kiểm tra tổ hợp phím nguy hiểm theo OS
    /// (chặn chuyển TTY `Ctrl+Alt+F1..F12` trên Linux, tổ hợp hệ thống trên Windows).
    let isDangerous (hotkey: ParsedHotkey) (os: OsKind) : bool =
        let canonical = format hotkey os
        let dangerous =
            match os with
            | OsKind.Windows ->
                [ "Win+L"; "Ctrl+Alt+Delete"; "Alt+Tab"; "Win+D"; "Ctrl+Esc"; "Win+Tab" ]
            | OsKind.Linux ->
                [ for i in 1 .. 12 -> sprintf "Ctrl+Alt+F%d" i ] @ [ "Alt+Tab"; "Super+L" ]
            | OsKind.MacOS ->
                [ "Cmd+Q"; "Cmd+W" ]

        dangerous
        |> List.exists (fun d -> String.Equals(d, canonical, StringComparison.OrdinalIgnoreCase))
