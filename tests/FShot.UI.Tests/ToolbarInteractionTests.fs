module FShot.UI.Tests.ToolbarInteractionTests

open System.Globalization
open Avalonia.Input
open FShot.Core.State
open FShot.Core.Domain
open FShot.UI.Localization
open FShot.UI.SkiaCanvas
open Xunit

// Xem 11_11_ToolbarHoverAndShortcutHint.md, mục 9.1.

let private allItems =
    (Toolbar.tools |> List.map ToolItem) @ (Toolbar.actions |> List.map ActionItem)

// ---------- UT-TBH-01 / 07: bảng tooltip đầy đủ ----------

[<Fact>]
let ``UT-TBH-01 mọi nút trên toolbar đều có tên tiếng Việt`` () =
    allItems
    |> List.iter (fun item ->
        let key = ToolbarInteraction.textKey item
        let entry = Map.tryFind key UiText.table
        Assert.True(entry.IsSome, sprintf "Thiếu khoá %s cho nút %A" key item)
        Assert.False(System.String.IsNullOrWhiteSpace entry.Value.Vi, sprintf "Thiếu tên tiếng Việt cho %A" item))

[<Fact>]
let ``UT-TBH-07 mọi nút trên toolbar đều có phím tắt`` () =
    allItems
    |> List.iter (fun item ->
        let label = ToolbarInteraction.shortcutLabel item
        Assert.True(label.IsSome, sprintf "Nút %A chưa có phím tắt" item))

// ---------- UT-TBH-02: không trùng phím ----------

[<Fact>]
let ``UT-TBH-02 không có hai nút trùng phím tắt`` () =
    let labels = allItems |> List.choose ToolbarInteraction.shortcutLabel
    let duplicates =
        labels
        |> List.countBy id
        |> List.filter (fun (_, n) -> n > 1)
        |> List.map fst
    Assert.True(List.isEmpty duplicates, sprintf "Phím tắt bị trùng: %A" duplicates)

// ---------- UT-TBH-10: tra chuỗi ----------

[<Fact>]
let ``UT-TBH-10 tiếng Việt trả về đúng bản dịch`` () =
    Assert.Equal("Bút chì", UiText.get Vi UiText.Keys.toolPencil)

[<Fact>]
let ``UT-TBH-10 tiếng Anh và tiếng Nhật trả về đúng bản dịch`` () =
    Assert.Equal("Pencil", UiText.get En UiText.Keys.toolPencil)
    Assert.Equal("鉛筆", UiText.get Ja UiText.Keys.toolPencil)

[<Fact>]
let ``UT-L10N-01 mọi khoá có đủ vi, en, ja`` () =
    for KeyValue (key, entry) in UiText.table do
        Assert.False(System.String.IsNullOrWhiteSpace entry.Vi, sprintf "%s thiếu vi" key)
        Assert.False(System.String.IsNullOrWhiteSpace entry.En, sprintf "%s thiếu en" key)
        Assert.False(System.String.IsNullOrWhiteSpace entry.Ja, sprintf "%s thiếu ja" key)

[<Fact>]
let ``UT-L10N-02 bảng thiếu bản dịch thì lùi về tiếng Việt`` () =
    let partial = Map.ofList [ "k", { UiText.Entry.Vi = "Chữ Việt"; UiText.Entry.En = ""; UiText.Entry.Ja = "" } ]
    Assert.Equal("Chữ Việt", UiText.lookup partial En "k")
    Assert.Equal("Chữ Việt", UiText.lookup partial Ja "k")
    Assert.Equal("khong-co", UiText.lookup partial Vi "khong-co")

[<Fact>]
let ``UT-TBH-10 khoá không tồn tại thì trả về chính khoá`` () =
    Assert.Equal("toolbar.khong.ton.tai", UiText.get Vi "toolbar.khong.ton.tai")

// ---------- UT-TBH-11: chọn ngôn ngữ ----------

[<Theory>]
[<InlineData("auto", "ja-JP", "Ja")>]
[<InlineData("auto", "vi-VN", "Vi")>]
[<InlineData("auto", "en-US", "En")>]
[<InlineData("auto", "fr-FR", "En")>]
[<InlineData("", "ja-JP", "Ja")>]
[<InlineData("vi", "ja-JP", "Vi")>]
[<InlineData("EN", "ja-JP", "En")>]
[<InlineData(" ja ", "vi-VN", "Ja")>]
let ``UT-TBH-11 chọn ngôn ngữ từ cấu hình và văn hoá Windows`` (configValue: string, cultureName: string, expected: string) =
    let language = UiText.resolveLanguage configValue (CultureInfo.GetCultureInfo cultureName)
    Assert.Equal(expected, sprintf "%A" language)

// ---------- UT-TBH-03: quyết định con trỏ ----------

let private baseInput = {
    SelectionState = SelectionState.Selected
    IsSelectionTool = true
    HandleUnderPointer = None
    IsInsideSelection = false
    IsDragging = false
    Toolbar = NotOnToolbar
}

[<Fact>]
let ``UT-TBH-03 nút bật trên toolbar dùng con trỏ bàn tay`` () =
    let input = { baseInput with Toolbar = EnabledButton (ToolItem PencilTool) }
    Assert.Equal(HandCursor, ToolbarInteraction.decideCursor input)

[<Fact>]
let ``UT-TBH-03 nút tắt và nền toolbar dùng con trỏ mũi tên`` () =
    Assert.Equal(ArrowCursor, ToolbarInteraction.decideCursor { baseInput with Toolbar = DisabledButton (ActionItem UndoAction) })
    Assert.Equal(ArrowCursor, ToolbarInteraction.decideCursor { baseInput with Toolbar = ToolbarBackground })

[<Fact>]
let ``UT-TBH-03 công cụ vẽ đang chọn vẫn hiện bàn tay trên nút`` () =
    let input = { baseInput with IsSelectionTool = false; Toolbar = EnabledButton (ActionItem CopyAction) }
    Assert.Equal(HandCursor, ToolbarInteraction.decideCursor input)

[<Fact>]
let ``UT-TBH-03 đang kéo đi ngang toolbar thì không đổi sang con trỏ toolbar`` () =
    let input = {
        baseInput with
            SelectionState = SelectionState.Moving
            IsDragging = true
            Toolbar = EnabledButton (ToolItem PencilTool)
    }
    Assert.Equal(MoveCursor, ToolbarInteraction.decideCursor input)

    let drawing = { baseInput with IsSelectionTool = false; IsDragging = true; Toolbar = ToolbarBackground }
    Assert.Equal(CrossCursor, ToolbarInteraction.decideCursor drawing)

[<Fact>]
let ``UT-TBH-03 ngoài toolbar giữ nguyên hành vi cũ`` () =
    // Handle co giãn.
    Assert.Equal(TopLeftCornerCursor, ToolbarInteraction.decideCursor { baseInput with HandleUnderPointer = Some ResizeHandle.BottomRight })
    Assert.Equal(TopRightCornerCursor, ToolbarInteraction.decideCursor { baseInput with HandleUnderPointer = Some ResizeHandle.TopRight })
    Assert.Equal(NorthSouthCursor, ToolbarInteraction.decideCursor { baseInput with HandleUnderPointer = Some ResizeHandle.Top })
    Assert.Equal(WestEastCursor, ToolbarInteraction.decideCursor { baseInput with HandleUnderPointer = Some ResizeHandle.Left })
    // Trong / ngoài vùng chọn với công cụ Chọn.
    Assert.Equal(MoveCursor, ToolbarInteraction.decideCursor { baseInput with IsInsideSelection = true })
    Assert.Equal(CrossCursor, ToolbarInteraction.decideCursor baseInput)
    // Công cụ vẽ: luôn Cross kể cả trên handle.
    Assert.Equal(CrossCursor, ToolbarInteraction.decideCursor { baseInput with IsSelectionTool = false; HandleUnderPointer = Some ResizeHandle.Top; IsInsideSelection = true })
    // Chưa có vùng chọn / đang quét.
    Assert.Equal(CrossCursor, ToolbarInteraction.decideCursor { baseInput with SelectionState = SelectionState.Idle })
    Assert.Equal(CrossCursor, ToolbarInteraction.decideCursor { baseInput with SelectionState = SelectionState.Selecting; IsDragging = true })
    // Đang co giãn.
    Assert.Equal(WestEastCursor, ToolbarInteraction.decideCursor { baseInput with SelectionState = SelectionState.Resizing ResizeHandle.Right; IsDragging = true; HandleUnderPointer = Some ResizeHandle.Right })

[<Fact>]
let ``isEnabled chỉ tắt Undo Redo khi lịch sử không cho phép`` () =
    Assert.False(ToolbarInteraction.isEnabled false true (ActionItem UndoAction))
    Assert.False(ToolbarInteraction.isEnabled true false (ActionItem RedoAction))
    Assert.True(ToolbarInteraction.isEnabled false false (ActionItem CopyAction))
    Assert.True(ToolbarInteraction.isEnabled false false (ToolItem PencilTool))

// ---------- Bảng phím dùng chung (11_12, mục 1.5) ----------

[<Fact>]
let ``allItems khớp đúng các nút trên toolbar`` () =
    Assert.Equal<Set<ToolbarItem>>(Set.ofList allItems, Set.ofList ToolbarInteraction.allItems)

[<Fact>]
let ``UT-KEY-01 chữ hiển thị trong tooltip giữ nguyên như 11_11`` () =
    let expected = [
        ToolItem SelectionTool, "S"; ToolItem PencilTool, "P"; ToolItem LineTool, "L"; ToolItem ArrowTool, "A"
        ToolItem RectangleTool, "R"; ToolItem CircleTool, "C"; ToolItem MarkerTool, "M"; ToolItem TextTool, "T"
        ToolItem PixelateTool, "B"; ToolItem InvertTool, "I"; ToolItem CircleCounterTool, "N"; ToolItem IconTool, "G"
        ActionItem UndoAction, "Ctrl+Z"; ActionItem RedoAction, "Ctrl+Shift+Z"; ActionItem CopyAction, "Ctrl+C"
        ActionItem SaveAction, "Ctrl+S"; ActionItem PinAction, "Ctrl+P"; ActionItem CancelAction, "Esc"
    ]
    for (item, label) in expected do
        Assert.Equal(Some label, ToolbarInteraction.shortcutLabel item)

[<Fact>]
let ``UT-KEY-02 Ctrl phải trùng, Shift không ảnh hưởng phím công cụ`` () =
    Assert.Equal(Some (ToolItem PencilTool), ToolbarInteraction.tryMatch Key.P false false)
    Assert.Equal(Some (ToolItem PencilTool), ToolbarInteraction.tryMatch Key.P false true)
    Assert.Equal(Some (ActionItem PinAction), ToolbarInteraction.tryMatch Key.P true false)
    Assert.Equal(None, ToolbarInteraction.tryMatch Key.L true false)

[<Fact>]
let ``UT-KEY-03 Undo Redo Copy`` () =
    Assert.Equal(Some (ActionItem UndoAction), ToolbarInteraction.tryMatch Key.Z true false)
    Assert.Equal(Some (ActionItem RedoAction), ToolbarInteraction.tryMatch Key.Z true true)
    Assert.Equal(Some (ActionItem RedoAction), ToolbarInteraction.tryMatch Key.Y true false)
    Assert.Equal(Some (ActionItem CopyAction), ToolbarInteraction.tryMatch Key.C true false)
    Assert.Equal(Some (ActionItem CopyAction), ToolbarInteraction.tryMatch Key.Enter false false)
    Assert.Equal(Some (ToolItem CircleTool), ToolbarInteraction.tryMatch Key.C false false)
    Assert.Equal(Some (ActionItem SaveAction), ToolbarInteraction.tryMatch Key.S true false)
    Assert.Equal(Some (ToolItem SelectionTool), ToolbarInteraction.tryMatch Key.S false false)

[<Fact>]
let ``UT-KEY-04 Esc không gửi sự kiện từ bảng`` () =
    Assert.Equal(None, ToolbarInteraction.tryMatch Key.Escape false false)

[<Fact>]
let ``UT-KEY-05 không có hai nút dùng chung một tổ hợp phím`` () =
    let chords = ToolbarInteraction.allItems |> List.collect ToolbarInteraction.bindings
    let duplicates = chords |> List.countBy id |> List.filter (fun (_, n) -> n > 1) |> List.map fst
    Assert.True(List.isEmpty duplicates, sprintf "Tổ hợp bị trùng: %A" duplicates)

[<Fact>]
let ``UT-KEY-06 nút sang sự kiện OverlayState`` () =
    Assert.Equal(Some (OverlayEvent.SelectTool PencilTool), ToolbarInteraction.toOverlayEvent (ToolItem PencilTool))
    Assert.Equal(Some OverlayEvent.Copy, ToolbarInteraction.toOverlayEvent (ActionItem CopyAction))
    Assert.Equal(Some OverlayEvent.Undo, ToolbarInteraction.toOverlayEvent (ActionItem UndoAction))
    Assert.Equal(Some (OverlayEvent.ToolbarAction PinAction), ToolbarInteraction.toOverlayEvent (ActionItem PinAction))
    Assert.Equal(None, ToolbarInteraction.toOverlayEvent (ActionItem CancelAction))

[<Fact>]
let ``Mọi nút trừ Hủy đều gửi được sự kiện từ bảng`` () =
    for item in ToolbarInteraction.allItems do
        if ToolbarInteraction.isDispatchedFromTable item then
            Assert.True((ToolbarInteraction.toOverlayEvent item).IsSome, sprintf "%A không có sự kiện" item)
