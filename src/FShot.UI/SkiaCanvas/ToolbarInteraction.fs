namespace FShot.UI.SkiaCanvas

open FShot.Core.Domain
open FShot.UI.Localization

/// Một nút trên toolbar: công cụ vẽ hoặc thao tác.
type ToolbarItem =
    | ToolItem of ToolKind
    | ActionItem of ToolbarAction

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

    /// Phím tắt hiển thị trong tooltip. Phải khớp với hàm xử lý phím trong CaptureCanvas.OnKeyDown.
    /// Phím phụ (Ctrl+Y cho Làm lại, Enter cho Sao chép) không hiển thị để tooltip gọn.
    let shortcutLabel (item: ToolbarItem) : string option =
        match item with
        | ToolItem SelectionTool -> Some "S"
        | ToolItem PencilTool -> Some "P"
        | ToolItem LineTool -> Some "L"
        | ToolItem ArrowTool -> Some "A"
        | ToolItem RectangleTool -> Some "R"
        | ToolItem CircleTool -> Some "C"
        | ToolItem MarkerTool -> Some "M"
        | ToolItem TextTool -> Some "T"
        | ToolItem PixelateTool -> Some "B"
        | ToolItem InvertTool -> Some "I"
        | ToolItem CircleCounterTool -> Some "N"
        | ToolItem IconTool -> Some "G"
        | ActionItem UndoAction -> Some "Ctrl+Z"
        | ActionItem RedoAction -> Some "Ctrl+Shift+Z"
        | ActionItem CopyAction -> Some "Ctrl+C"
        | ActionItem SaveAction -> Some "Ctrl+S"
        | ActionItem PinAction -> Some "Ctrl+P"
        | ActionItem CancelAction -> Some "Esc"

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
