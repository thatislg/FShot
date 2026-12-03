module FShot.UI.Tests.ToolbarVisualsTests

open FShot.Core.Domain
open FShot.Core.Geometry
open FShot.UI.SkiaCanvas
open Xunit

// Xem 11_11_ToolbarHoverAndShortcutHint.md, mục 9.1.

let private rgb r g b : Color = { R = r; G = g; B = b; A = 255uy }
let private contrast = rgb 15uy 23uy 42uy

// ---------- UT-TBH-06: chuyển động phóng icon ----------

[<Fact>]
let ``UT-TBH-06 đầu và cuối chuyển động đúng giá trị`` () =
    Assert.Equal(1.0, ToolbarVisuals.animatedValue 1.0 1.5 0.0 120.0 Easing.EaseOut)
    Assert.Equal(1.5, ToolbarVisuals.animatedValue 1.0 1.5 120.0 120.0 Easing.EaseOut)
    Assert.Equal(1.5, ToolbarVisuals.animatedValue 1.0 1.5 500.0 120.0 Easing.EaseOut)

[<Fact>]
let ``UT-TBH-06 giữa chuyển động không vượt quá hai đầu`` () =
    for easing in [ Easing.Linear; Easing.EaseOut; Easing.EaseInOut ] do
        for t in 1.0 .. 1.0 .. 119.0 do
            let up = ToolbarVisuals.animatedValue 1.0 1.5 t 120.0 easing
            Assert.InRange(up, 1.0, 1.5)
            let down = ToolbarVisuals.animatedValue 1.5 1.0 t 120.0 easing
            Assert.InRange(down, 1.0, 1.5)

[<Fact>]
let ``UT-TBH-06 thời lượng bằng 0 nhảy thẳng tới đích`` () =
    Assert.Equal(2.0, ToolbarVisuals.animatedValue 1.0 2.0 0.0 0.0 Easing.Linear)

[<Fact>]
let ``Icon hover 28px và nhấn 26px trên nền 24px`` () =
    Assert.Equal(28.0, ToolbarVisuals.baseIconSize * ToolbarVisuals.hoverScale, 6)
    Assert.Equal(26.0, ToolbarVisuals.baseIconSize * ToolbarVisuals.pressedScale, 6)

// ---------- UT-TBH-08: icon trên nền Active đọc được ----------

[<Fact>]
let ``UT-TBH-08 màu chính tối thì icon Active trắng`` () =
    let palette = ToolbarVisuals.derivePalette (rgb 0x7Cuy 0x3Auy 0xEDuy) contrast   // tím
    Assert.Equal(ToolbarVisuals.white, palette.ActiveIcon)

[<Fact>]
let ``UT-TBH-08 màu chính sáng thì icon Active nâu đậm`` () =
    for u in [ rgb 0xFAuy 0xCCuy 0x15uy; rgb 255uy 255uy 255uy ] do                     // vàng, trắng
        let palette = ToolbarVisuals.derivePalette u contrast
        Assert.Equal(ToolbarVisuals.darkIcon, palette.ActiveIcon)

[<Fact>]
let ``Màu Active đi theo màu người dùng chọn`` () =
    let u = rgb 0x7Cuy 0x3Auy 0xEDuy
    let palette = ToolbarVisuals.derivePalette u contrast
    Assert.Equal(ToolbarVisuals.ofCore u, palette.ActiveFill)

// ---------- UT-TBH-09: hover luôn nhìn thấy ----------

[<Fact>]
let ``UT-TBH-09 hover vẫn phân biệt được với nền khi màu chính gần trắng hoặc kem`` () =
    let background =
        let b = ToolbarVisuals.toolbarBackground
        Avalonia.Media.Color.FromRgb(b.R, b.G, b.B)
    for u in [ rgb 255uy 255uy 255uy; rgb 0xFFuy 0xFDuy 0xF9uy; rgb 0xE5uy 0xE7uy 0xEBuy; rgb 0x38uy 0xBDuy 0xF8uy ] do
        let palette = ToolbarVisuals.derivePalette u contrast
        let ratio = ToolbarVisuals.contrastRatio palette.HoverFill background
        Assert.True(ratio >= ToolbarVisuals.minHoverContrast, sprintf "Hover quá mờ với màu %A: %.3f" u ratio)

[<Fact>]
let ``Tooltip đổi màu chữ theo màu tương phản`` () =
    let dark = ToolbarVisuals.derivePalette (rgb 0x38uy 0xBDuy 0xF8uy) (rgb 15uy 23uy 42uy)
    Assert.Equal(ToolbarVisuals.white, dark.TooltipText)
    let light = ToolbarVisuals.derivePalette (rgb 0x38uy 0xBDuy 0xF8uy) (rgb 255uy 255uy 255uy)
    Assert.Equal(ToolbarVisuals.black, light.TooltipText)

// ---------- indexOf khớp với thứ tự vẽ ----------

[<Fact>]
let ``indexOf trả về đúng vị trí nút`` () =
    Assert.Equal(Some 0, Toolbar.indexOf (ToolItem SelectionTool))
    Assert.Equal(Some Toolbar.toolCount, Toolbar.indexOf (ActionItem UndoAction))
    Assert.Equal(Some (Toolbar.totalItemCount - 1), Toolbar.indexOf (ActionItem CancelAction))

// ---------- UT-TBH-04: vị trí tooltip ----------

let private canvasW, canvasH = 1920.0, 1080.0
let private tipSize = Avalonia.Size(120.0, 24.0)

let private inside (p: Avalonia.Point) =
    p.X >= 4.0 && p.Y >= 4.0 && p.X + tipSize.Width <= canvasW - 4.0 && p.Y + tipSize.Height <= canvasH - 4.0

[<Fact>]
let ``UT-TBH-04 toolbar dưới vùng chọn thì tooltip nằm dưới toolbar, căn giữa nút`` () =
    let tb = Avalonia.Rect(500.0, 600.0, 760.0, 44.0)
    let button = Avalonia.Rect(504.0, 604.0, 36.0, 36.0)
    let p = Toolbar.tooltipOrigin BottomHorizontal tb button tipSize canvasW canvasH
    Assert.Equal(tb.Bottom + 6.0, p.Y)
    Assert.Equal(button.Center.X - tipSize.Width / 2.0, p.X)

[<Fact>]
let ``UT-TBH-04 toolbar trên vùng chọn thì tooltip nằm trên toolbar`` () =
    let tb = Avalonia.Rect(500.0, 300.0, 760.0, 44.0)
    let button = Avalonia.Rect(504.0, 304.0, 36.0, 36.0)
    let p = Toolbar.tooltipOrigin TopHorizontal tb button tipSize canvasW canvasH
    Assert.Equal(tb.Y - 6.0 - tipSize.Height, p.Y)

[<Fact>]
let ``UT-TBH-04 toolbar dọc phải và trái đặt tooltip ra phía ngoài`` () =
    let tbRight = Avalonia.Rect(900.0, 200.0, 44.0, 760.0)
    let button = Avalonia.Rect(904.0, 204.0, 36.0, 36.0)
    let pr = Toolbar.tooltipOrigin RightVertical tbRight button tipSize canvasW canvasH
    Assert.Equal(tbRight.Right + 6.0, pr.X)
    let tbLeft = Avalonia.Rect(400.0, 200.0, 44.0, 760.0)
    let buttonL = Avalonia.Rect(404.0, 204.0, 36.0, 36.0)
    let pl = Toolbar.tooltipOrigin LeftVertical tbLeft buttonL tipSize canvasW canvasH
    Assert.Equal(tbLeft.X - 6.0 - tipSize.Width, pl.X)

[<Fact>]
let ``UT-TBH-04 không đủ chỗ thì lật sang phía đối diện`` () =
    // Toolbar sát đáy màn hình: tooltip phải lật lên trên.
    let tb = Avalonia.Rect(500.0, canvasH - 50.0, 760.0, 44.0)
    let button = Avalonia.Rect(504.0, canvasH - 46.0, 36.0, 36.0)
    let p = Toolbar.tooltipOrigin BottomHorizontal tb button tipSize canvasW canvasH
    Assert.Equal(tb.Y - 6.0 - tipSize.Height, p.Y)
    // Toolbar dọc sát mép phải: lật sang trái.
    let tbR = Avalonia.Rect(canvasW - 50.0, 200.0, 44.0, 760.0)
    let btnR = Avalonia.Rect(canvasW - 46.0, 204.0, 36.0, 36.0)
    let pr = Toolbar.tooltipOrigin RightVertical tbR btnR tipSize canvasW canvasH
    Assert.Equal(tbR.X - 6.0 - tipSize.Width, pr.X)

[<Fact>]
let ``UT-TBH-04 tooltip luôn nằm trong canvas sau khi kẹp`` () =
    // Nút đầu tiên sát mép trái và nút cuối sát mép phải.
    let tb = Avalonia.Rect(0.0, 600.0, 760.0, 44.0)
    let first = Avalonia.Rect(4.0, 604.0, 36.0, 36.0)
    Assert.True(inside (Toolbar.tooltipOrigin BottomHorizontal tb first tipSize canvasW canvasH))
    let tb2 = Avalonia.Rect(canvasW - 760.0, 600.0, 760.0, 44.0)
    let last = Avalonia.Rect(canvasW - 40.0, 604.0, 36.0, 36.0)
    Assert.True(inside (Toolbar.tooltipOrigin BottomHorizontal tb2 last tipSize canvasW canvasH))
    // Toolbar dọc sát đáy.
    let tb3 = Avalonia.Rect(900.0, canvasH - 760.0, 44.0, 760.0)
    let low = Avalonia.Rect(904.0, canvasH - 40.0, 36.0, 36.0)
    Assert.True(inside (Toolbar.tooltipOrigin RightVertical tb3 low tipSize canvasW canvasH))

[<Fact>]
let ``Nút tắt có ghi chú, nút khác thì không`` () =
    Assert.True((ToolbarInteraction.disabledHintKey (ActionItem UndoAction)).IsSome)
    Assert.True((ToolbarInteraction.disabledHintKey (ActionItem RedoAction)).IsSome)
    Assert.True((ToolbarInteraction.disabledHintKey (ToolItem PencilTool)).IsNone)

[<Fact>]
let ``itemAt khớp với indexOf`` () =
    for i in 0 .. Toolbar.totalItemCount - 1 do
        let item = Toolbar.itemAt i
        Assert.True(item.IsSome)
        Assert.Equal(Some i, Toolbar.indexOf item.Value)
    Assert.True((Toolbar.itemAt Toolbar.totalItemCount).IsNone)
