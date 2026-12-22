namespace FShot.Platform.MacOS.UX

open System
open FShot.Platform.Abstractions.Hotkeys

/// Các hàm hỗ trợ thích ứng UX cô lập riêng cho macOS
/// (không ảnh hưởng Windows/Linux).
/// Xem tài liệu 03_02_MinimalUiAndBuildIntegration.md, mục 3.
module MacUxHelpers =

    /// Chuỗi ưu tiên font trên macOS hỗ trợ Latin, Tiếng Việt và Tiếng Nhật (`TextTool` / UI).
    let recommendedFontFamilies: string list =
        [
          "Inter"
          "SF Pro Text"
          "Hiragino Sans"
          "PingFang SC"
        ]

    /// Cờ cấu hình mặc định của Info.plist cho menu bar agent app (không chiếm chỗ trên Dock).
    [<Literal>]
    let RecommendedLsUIElement = true

    /// Tên file chuẩn cho icon menu bar đơn sắc (template image, tự đổi màu theo Light/Dark mode).
    [<Literal>]
    let MenuBarTemplateIconFile = "fshot-menubar-Template.png"

    /// Kiểm tra tên file tuân thủ quy ước `*Template.png` / `*Template@2x.png` của AppKit.
    let isTemplateMenuBarIconName (fileName: string) : bool =
        if String.IsNullOrWhiteSpace fileName then
            false
        else
            let name = IO.Path.GetFileNameWithoutExtension(fileName)
            let normalized =
                if name.EndsWith("@2x", StringComparison.OrdinalIgnoreCase) then
                    name.Substring(0, name.Length - 3)
                else
                    name
            normalized.EndsWith("Template", StringComparison.Ordinal)

    /// Định dạng phím bổ trợ theo chuẩn Apple (`Cmd`/`Option`/`Control`/`Shift` hoặc ký hiệu `⌘`/`⌥`/`⌃`/`⇧`).
    let formatModifiers (modifiers: KeyModifiers) (useSymbols: bool) : string list =
        let parts = ResizeArray<string>()
        if modifiers.HasFlag(KeyModifiers.Ctrl) then
            parts.Add(if useSymbols then "⌃" else "Control")
        if modifiers.HasFlag(KeyModifiers.Alt) then
            parts.Add(if useSymbols then "⌥" else "Option")
        if modifiers.HasFlag(KeyModifiers.Shift) then
            parts.Add(if useSymbols then "⇧" else "Shift")
        if modifiers.HasFlag(KeyModifiers.Meta) then
            parts.Add(if useSymbols then "⌘" else "Cmd")
        parts |> Seq.toList

    /// Định dạng tên phím logic ngắn gọn để hiển thị trên `SettingsWindow` / `AboutWindow`.
    let formatKey (key: LogicalHotkeyKey) : string =
        match key with
        | Letter c -> string (Char.ToUpperInvariant(c))
        | Digit d -> string d
        | Function n -> sprintf "F%d" n
        | PrintScreen -> "PrintScreen"
        | ArrowLeft -> "←"
        | ArrowRight -> "→"
        | ArrowUp -> "↑"
        | ArrowDown -> "↓"
        | Space -> "Space"
        | Enter -> "Return"
        | Escape -> "Esc"
        | Tab -> "Tab"
        | Backspace -> "Delete"
        | Delete -> "FwdDelete"
        | other -> sprintf "%A" other

    /// Định dạng tổ hợp phím hiển thị theo phong cách macOS (`Cmd+Shift+X` hoặc `⌘⇧X`).
    let formatShortcutForDisplay (parsed: ParsedHotkey) (useSymbols: bool) : string =
        let mods = formatModifiers parsed.Modifiers useSymbols
        let keyText = formatKey parsed.Key
        if useSymbols then
            String.Concat(mods) + keyText
        else
            String.Join("+", mods @ [ keyText ])
