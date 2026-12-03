module FShot.UI.Tests.ToolbarInteractionTests

open System.Globalization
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
let ``UT-TBH-10 en và ja chưa dịch thì lùi về tiếng Việt`` () =
    Assert.Equal("Bút chì", UiText.get En UiText.Keys.toolPencil)
    Assert.Equal("Bút chì", UiText.get Ja UiText.Keys.toolPencil)

[<Fact>]
let ``UT-TBH-10 khoá không tồn tại thì trả về chính khoá`` () =
    Assert.Equal("toolbar.khong.ton.tai", UiText.get Vi "toolbar.khong.ton.tai")

// ---------- UT-TBH-11: chọn ngôn ngữ ----------

[<Theory>]
[<InlineData("auto", "ja-JP", "Ja")>]
[<InlineData("auto", "vi-VN", "Vi")>]
[<InlineData("auto", "en-US", "En")>]
[<InlineData("auto", "fr-FR", "Vi")>]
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
