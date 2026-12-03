namespace FShot.UI.SkiaCanvas

open Avalonia.Input
open FShot.Core.Domain
open FShot.Core.State
open FShot.UI.Localization

/// Một nút trên toolbar: công cụ vẽ hoặc thao tác.
type ToolbarItem =
    | ToolItem of ToolKind
    | ActionItem of ToolbarAction

/// Một tổ hợp phím: phím vật lý + có giữ Ctrl / Shift hay không.
/// Xem 11_12_ShortcutTable_And_Localization.md, mục 1.
type KeyChord = {
    Key: Key
    Ctrl: bool
    Shift: bool
}

/// Loại con trỏ chuột trên Overlay (chưa gắn với đối tượng Cursor của Avalonia
/// để hàm quyết định con trỏ là hàm thuần, test được).
type CursorKind =
    | CrossCursor
    | MoveCursor
    | HandCursor
    | ArrowCursor
    | TopLeftCornerCursor
    | TopRightCornerCursor
    | NorthSouthCursor
    | WestEastCursor

/// Chuột đang ở đâu so với toolbar.
type ToolbarPointerTarget =
    /// Không nằm trên toolbar (hoặc toolbar đang ẩn).
    | NotOnToolbar
    /// Nằm trên nền, khe hở hoặc separator của toolbar.
    | ToolbarBackground
    /// Nằm trên một nút đang bật.
    | EnabledButton of ToolbarItem
    /// Nằm trên một nút đang tắt (Undo/Redo khi không khả dụng).
    | DisabledButton of ToolbarItem

/// Dữ liệu đầu vào để quyết định con trỏ.
type CursorInput = {
    SelectionState: SelectionState
    IsSelectionTool: bool
    /// Handle co giãn nằm dưới chuột (nếu có).
    HandleUnderPointer: ResizeHandle option
    /// Chuột có nằm trong vùng chọn không.
    IsInsideSelection: bool
    /// Đang kéo: quét vùng chọn, di chuyển/co giãn vùng chọn, vẽ hoặc kéo chú thích.
    IsDragging: bool
    Toolbar: ToolbarPointerTarget
}

/// Phím tắt, tên hiển thị và quyết định con trỏ cho toolbar.
/// Xem 11_11_ToolbarHoverAndShortcutHint.md, mục 4 và 6.
module ToolbarInteraction =

    /// Mọi nút có thể có trên toolbar (không phụ thuộc thứ tự hiển thị).
    let allItems : ToolbarItem list =
        [ ToolItem SelectionTool
          ToolItem PencilTool
          ToolItem LineTool
          ToolItem ArrowTool
          ToolItem RectangleTool
          ToolItem CircleTool
          ToolItem MarkerTool
          ToolItem TextTool
          ToolItem PixelateTool
          ToolItem InvertTool
          ToolItem CircleCounterTool
          ToolItem IconTool
          ActionItem UndoAction
          ActionItem RedoAction
          ActionItem CopyAction
          ActionItem SaveAction
          ActionItem PinAction
          ActionItem CancelAction ]

    let private plain (key: Key) = { Key = key; Ctrl = false; Shift = false }
    let private ctrl (key: Key) = { Key = key; Ctrl = true; Shift = false }
    let private ctrlShift (key: Key) = { Key = key; Ctrl = true; Shift = true }

    /// Bảng gán phím duy nhất cho toolbar (11_12, mục 1.2).
    /// Tổ hợp đầu tiên là tổ hợp hiển thị trong tooltip; các tổ hợp sau là phím phụ.
    /// Hàm xử lý phím của CaptureCanvas và tooltip cùng đọc bảng này.
    let bindings (item: ToolbarItem) : KeyChord list =
        match item with
        | ToolItem SelectionTool -> [ plain Key.S ]
        | ToolItem PencilTool -> [ plain Key.P ]
        | ToolItem LineTool -> [ plain Key.L ]
        | ToolItem ArrowTool -> [ plain Key.A ]
        | ToolItem RectangleTool -> [ plain Key.R ]
        | ToolItem CircleTool -> [ plain Key.C ]
        | ToolItem MarkerTool -> [ plain Key.M ]
        | ToolItem TextTool -> [ plain Key.T ]
        | ToolItem PixelateTool -> [ plain Key.B ]
        | ToolItem InvertTool -> [ plain Key.I ]
        | ToolItem CircleCounterTool -> [ plain Key.N ]
        | ToolItem IconTool -> [ plain Key.G ]
        | ActionItem UndoAction -> [ ctrl Key.Z ]
        | ActionItem RedoAction -> [ ctrlShift Key.Z; ctrl Key.Y ]
        | ActionItem CopyAction -> [ ctrl Key.C; plain Key.Enter ]
        | ActionItem SaveAction -> [ ctrl Key.S ]
        | ActionItem PinAction -> [ ctrl Key.P ]
        | ActionItem CancelAction -> [ plain Key.Escape ]

    /// Chữ hiển thị của một tổ hợp phím, ví dụ "Ctrl+Shift+Z", "Esc", "P".
    let formatChord (chord: KeyChord) : string =
        let keyName =
            match chord.Key with
            | Key.Escape -> "Esc"
            | Key.Enter -> "Enter"
            | key -> string key
        [ if chord.Ctrl then "Ctrl"
          if chord.Shift then "Shift"
          keyName ]
        |> String.concat "+"

    /// Phím tắt hiển thị trong tooltip: tổ hợp đầu tiên trong bảng gán phím.
    let shortcutLabel (item: ToolbarItem) : string option =
        bindings item |> List.tryHead |> Option.map formatChord

    /// Nút có được kích hoạt trực tiếp từ bảng phím không.
    /// Hủy (Esc) chỉ để hiển thị: Esc vẫn đi đường huỷ cũ của OverlayState và ô gõ chữ.
    let isDispatchedFromTable (item: ToolbarItem) : bool =
        item <> ActionItem CancelAction

    /// Tìm nút ứng với tổ hợp phím đang bấm (11_12, mục 1.3).
    /// Ctrl phải trùng đúng; tổ hợp có Shift chỉ khớp khi giữ Shift, tổ hợp không Shift khớp bất kể Shift;
    /// nhiều tổ hợp cùng khớp thì ưu tiên tổ hợp có Shift.
    let tryMatch (key: Key) (ctrlPressed: bool) (shiftPressed: bool) : ToolbarItem option =
        let candidates =
            allItems
            |> List.filter isDispatchedFromTable
            |> List.collect (fun item -> bindings item |> List.map (fun chord -> item, chord))
            |> List.filter (fun (_, chord) ->
                chord.Key = key
                && chord.Ctrl = ctrlPressed
                && (not chord.Shift || shiftPressed))
        match candidates |> List.tryFind (fun (_, chord) -> chord.Shift) with
        | Some (item, _) -> Some item
        | None -> candidates |> List.tryHead |> Option.map fst

    /// Sự kiện OverlayState tương ứng với nút (giữ nguyên các sự kiện hàm xử lý phím đã dùng trước đây).
    let toOverlayEvent (item: ToolbarItem) : OverlayEvent option =
        match item with
        | ToolItem tool -> Some (OverlayEvent.SelectTool tool)
        | ActionItem UndoAction -> Some OverlayEvent.Undo
        | ActionItem RedoAction -> Some OverlayEvent.Redo
        | ActionItem CopyAction -> Some OverlayEvent.Copy
        | ActionItem SaveAction -> Some OverlayEvent.Save
        | ActionItem PinAction -> Some (OverlayEvent.ToolbarAction PinAction)
        | ActionItem CancelAction -> None

    /// Khoá chuỗi tên hiển thị của nút (tra bằng UiText.get).
    let textKey (item: ToolbarItem) : string =
        match item with
        | ToolItem SelectionTool -> UiText.Keys.toolSelection
        | ToolItem PencilTool -> UiText.Keys.toolPencil
        | ToolItem LineTool -> UiText.Keys.toolLine
        | ToolItem ArrowTool -> UiText.Keys.toolArrow
        | ToolItem RectangleTool -> UiText.Keys.toolRectangle
        | ToolItem CircleTool -> UiText.Keys.toolCircle
        | ToolItem MarkerTool -> UiText.Keys.toolMarker
        | ToolItem TextTool -> UiText.Keys.toolText
        | ToolItem PixelateTool -> UiText.Keys.toolPixelate
        | ToolItem InvertTool -> UiText.Keys.toolInvert
        | ToolItem CircleCounterTool -> UiText.Keys.toolCircleCounter
        | ToolItem IconTool -> UiText.Keys.toolIcon
        | ActionItem UndoAction -> UiText.Keys.actionUndo
        | ActionItem RedoAction -> UiText.Keys.actionRedo
        | ActionItem CopyAction -> UiText.Keys.actionCopy
        | ActionItem SaveAction -> UiText.Keys.actionSave
        | ActionItem PinAction -> UiText.Keys.actionPin
        | ActionItem CancelAction -> UiText.Keys.actionCancel

    /// Ghi chú hiện trong tooltip khi nút đang tắt (chỉ Undo/Redo có thể tắt).
    let disabledHintKey (item: ToolbarItem) : string option =
        match item with
        | ActionItem UndoAction -> Some UiText.Keys.hintNothingToUndo
        | ActionItem RedoAction -> Some UiText.Keys.hintNothingToRedo
        | _ -> None

    /// Nút có đang bật không. Chỉ Undo/Redo phụ thuộc lịch sử; các nút khác luôn bật.
    let isEnabled (canUndo: bool) (canRedo: bool) (item: ToolbarItem) : bool =
        match item with
        | ActionItem UndoAction -> canUndo
        | ActionItem RedoAction -> canRedo
        | _ -> true

    /// Con trỏ cho handle co giãn (giữ nguyên ánh xạ cũ của CaptureCanvas).
    let private handleCursor (handle: ResizeHandle) : CursorKind =
        match handle with
        | ResizeHandle.TopLeft | ResizeHandle.BottomRight -> TopLeftCornerCursor
        | ResizeHandle.TopRight | ResizeHandle.BottomLeft -> TopRightCornerCursor
        | ResizeHandle.Top | ResizeHandle.Bottom -> NorthSouthCursor
        | ResizeHandle.Left | ResizeHandle.Right -> WestEastCursor

    /// Quyết định con trỏ (mục 4.1).
    /// Khi không kéo, toolbar được ưu tiên: nút bật → bàn tay; nút tắt / nền toolbar → mũi tên.
    /// Các trường hợp còn lại giữ nguyên hành vi cũ.
    let decideCursor (input: CursorInput) : CursorKind =
        let toolbarCursor =
            if input.IsDragging then None
            else
                match input.Toolbar with
                | EnabledButton _ -> Some HandCursor
                | DisabledButton _
                | ToolbarBackground -> Some ArrowCursor
                | NotOnToolbar -> None

        match toolbarCursor with
        | Some cursor -> cursor
        | None ->
            match input.SelectionState with
            | SelectionState.Selected when input.IsSelectionTool ->
                match input.HandleUnderPointer with
                | Some handle -> handleCursor handle
                | None -> if input.IsInsideSelection then MoveCursor else CrossCursor
            | SelectionState.Resizing _ ->
                match input.HandleUnderPointer with
                | Some handle -> handleCursor handle
                | None -> CrossCursor
            | SelectionState.Moving -> MoveCursor
            | _ -> CrossCursor
