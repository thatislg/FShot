namespace FShot.UI.SkiaCanvas

open Avalonia
open Avalonia.Controls
open Avalonia.Input
open Avalonia.Media
open Avalonia.Media.Imaging
open Avalonia.VisualTree
open Avalonia.Platform.Storage
open FShot.Core.Domain
open FShot.Core.Geometry
open FShot.Core.State
open FShot.Core.State.OverlayStateLogic

open System
open System.IO
open System.Runtime.InteropServices
open System.Diagnostics

open Avalonia.Threading
open Avalonia.Controls.ApplicationLifetimes
open FShot.UI
open FShot.UI.Logging
open FShot.UI.SkiaCanvas
open FShot.UI.Windows

open FShot.Rendering.Skia.Renderers
open SkiaSharp

/// Vị trí đặt toolbar quanh vùng chọn.
type ToolbarPlacement =
    | BottomHorizontal
    | TopHorizontal
    | RightVertical
    | LeftVertical

/// Toolbar đơn giản bám quanh vùng chọn.
/// Tách ra module riêng để tránh xung đột indentation trong class body.
module Toolbar =

    let toolbarButtonSize = 36.0
    let toolbarGap = 4.0
    let toolbarPadding = 4.0
    let toolbarOffset = 8.0
    let groupGap = 12.0

    let tools = [
        SelectionTool
        PencilTool
        LineTool
        ArrowTool
        RectangleTool
        CircleTool
        MarkerTool
        TextTool
        PixelateTool
        InvertTool
        CircleCounterTool
        IconTool
    ]

    let actions = [
        UndoAction
        RedoAction
        CopyAction
        SaveAction
        PinAction
        CancelAction
    ]

    let toolCount = List.length tools
    let actionCount = List.length actions
    let totalItemCount = toolCount + actionCount

    let hasSeparator = actionCount > 0

    let sizeHorizontal () =
        let count = float totalItemCount
        let width =
            float toolCount * toolbarButtonSize + float (toolCount - 1) * toolbarGap
            + (if hasSeparator then groupGap * 2.0 + 1.0 else 0.0)
            + float actionCount * toolbarButtonSize + float (actionCount - 1) * toolbarGap
            + 2.0 * toolbarPadding
        let height = toolbarButtonSize + 2.0 * toolbarPadding
        Avalonia.Size(width, height)

    let sizeVertical () =
        let count = float totalItemCount
        let width = toolbarButtonSize + 2.0 * toolbarPadding
        let height =
            float toolCount * toolbarButtonSize + float (toolCount - 1) * toolbarGap
            + (if hasSeparator then groupGap * 2.0 + 1.0 else 0.0)
            + float actionCount * toolbarButtonSize + float (actionCount - 1) * toolbarGap
            + 2.0 * toolbarPadding
        Avalonia.Size(width, height)

    let choosePlacement
        (selection: FShot.Core.Geometry.Rect)
        (canvasWidth: float)
        (canvasHeight: float)
        : ToolbarPlacement =

        let p = selection
        let hSize = sizeHorizontal()
        let vSize = sizeVertical()

        let fitsBottom = p.Bottom + toolbarOffset + hSize.Height <= canvasHeight
        let fitsTop = p.Y - toolbarOffset - hSize.Height >= 0.0
        let fitsRight = p.Right + toolbarOffset + vSize.Width <= canvasWidth
        let fitsLeft = p.X - toolbarOffset - vSize.Width >= 0.0

        // Nếu vùng chọn hẹp hơn toolbar ngang, ưu tiên dọc.
        let useVertical = p.Width < hSize.Width

        if useVertical then
            if fitsRight then RightVertical
            elif fitsLeft then LeftVertical
            elif fitsBottom then BottomHorizontal
            else TopHorizontal
        else
            if fitsBottom then BottomHorizontal
            elif fitsTop then TopHorizontal
            elif fitsRight then RightVertical
            else LeftVertical

    let bounds
        (selection: FShot.Core.Geometry.Rect)
        (canvasWidth: float)
        (canvasHeight: float)
        : Avalonia.Rect =

        let placement = choosePlacement selection canvasWidth canvasHeight
        let p = selection
        let hSize = sizeHorizontal()
        let vSize = sizeVertical()

        match placement with
        | BottomHorizontal ->
            let x = p.X + p.Width / 2.0 - hSize.Width / 2.0
            let y = p.Bottom + toolbarOffset
            Avalonia.Rect(max 0.0 x, y, hSize.Width, hSize.Height)
        | TopHorizontal ->
            let x = p.X + p.Width / 2.0 - hSize.Width / 2.0
            let y = p.Y - toolbarOffset - hSize.Height
            Avalonia.Rect(max 0.0 x, max 0.0 y, hSize.Width, hSize.Height)
        | RightVertical ->
            let x = p.Right + toolbarOffset
            let y = p.Y + p.Height / 2.0 - vSize.Height / 2.0
            Avalonia.Rect(x, max 0.0 y, vSize.Width, vSize.Height)
        | LeftVertical ->
            let x = p.X - toolbarOffset - vSize.Width
            let y = p.Y + p.Height / 2.0 - vSize.Height / 2.0
            Avalonia.Rect(max 0.0 x, max 0.0 y, vSize.Width, vSize.Height)

    type ToolbarHit =
        | ToolHit of ToolKind
        | ActionHit of ToolbarAction

    let itemRect (tb: Avalonia.Rect) (i: int) : Avalonia.Rect =
        let isHorizontal = tb.Width >= tb.Height
        let isAction = i >= toolCount
        let localIndex = if isAction then i - toolCount else i
        let separatorThickness = 1.0
        let toolSpan = float toolCount * toolbarButtonSize + float (toolCount - 1) * toolbarGap
        let offset =
            if isAction then
                toolSpan + groupGap * 2.0 + separatorThickness + float localIndex * (toolbarButtonSize + toolbarGap)
            else
                float localIndex * (toolbarButtonSize + toolbarGap)

        if isHorizontal then
            Avalonia.Rect(tb.X + toolbarPadding + offset, tb.Y + toolbarPadding, toolbarButtonSize, toolbarButtonSize)
        else
            Avalonia.Rect(tb.X + toolbarPadding, tb.Y + toolbarPadding + offset, toolbarButtonSize, toolbarButtonSize)

    /// Chỉ số nút dưới điểm (0..totalItemCount-1), hoặc None nếu ở nền/khe hở/ngoài toolbar.
    let hitIndex (tb: Avalonia.Rect) (point: Avalonia.Point) : int option =
        if not (tb.Contains point) then
            None
        else
            [ 0 .. totalItemCount - 1 ]
            |> List.tryFind (fun i -> (itemRect tb i).Contains(point))

    /// Vị trí của một nút trên toolbar (dùng cho trạng thái hover theo chỉ số).
    let indexOf (item: ToolbarItem) : int option =
        match item with
        | ToolItem tool -> List.tryFindIndex ((=) tool) tools
        | ActionItem action ->
            List.tryFindIndex ((=) action) actions
            |> Option.map (fun i -> toolCount + i)

    let hitTool (tb: Avalonia.Rect) (point: Avalonia.Point) : ToolbarHit option =
        if not (tb.Contains point) then
            None
        else
            match hitIndex tb point with
            | Some i when i < toolCount ->
                Some (ToolbarHit.ToolHit (List.item i tools))
            | Some i when i >= toolCount && i < totalItemCount ->
                Some (ToolbarHit.ActionHit (List.item (i - toolCount) actions))
            | _ ->
                None

    /// Nút tại chỉ số i (theo thứ tự vẽ).
    let itemAt (i: int) : ToolbarItem option =
        if i >= 0 && i < toolCount then Some (ToolItem (List.item i tools))
        elif i >= toolCount && i < totalItemCount then Some (ActionItem (List.item (i - toolCount) actions))
        else None

    /// Góc trên-trái của tooltip (11_11, mục 6.4).
    /// Đặt về phía xa vùng chọn; không đủ chỗ thì lật sang phía đối diện; cuối cùng kẹp trong canvas.
    let tooltipOrigin
        (placement: ToolbarPlacement)
        (tb: Avalonia.Rect)
        (button: Avalonia.Rect)
        (size: Avalonia.Size)
        (canvasWidth: float)
        (canvasHeight: float)
        : Avalonia.Point =

        let gap = ToolbarVisuals.tooltipGap
        let margin = ToolbarVisuals.tooltipEdgeMargin
        let below = tb.Bottom + gap
        let above = tb.Y - gap - size.Height
        let right = tb.Right + gap
        let left = tb.X - gap - size.Width
        let centeredX = button.Center.X - size.Width / 2.0
        let centeredY = button.Center.Y - size.Height / 2.0

        let x, y =
            match placement with
            | BottomHorizontal ->
                centeredX, (if below + size.Height <= canvasHeight - margin then below else above)
            | TopHorizontal ->
                centeredX, (if above >= margin then above else below)
            | RightVertical ->
                (if right + size.Width <= canvasWidth - margin then right else left), centeredY
            | LeftVertical ->
                (if left >= margin then left else right), centeredY

        let clamp (v: float) (length: float) (limit: float) =
            let maxV = limit - margin - length
            if maxV < margin then margin else max margin (min v maxV)

        Avalonia.Point(clamp x size.Width canvasWidth, clamp y size.Height canvasHeight)

    /// Vẽ toolbar.
    /// palette: bảng màu suy từ tuỳ chỉnh của người dùng (11_11 mục 5.1).
    /// hoveredIndex / pressedIndex: nút đang được rê chuột / đang nhấn (chỉ nút bật).
    /// iconScale: hệ số phóng icon của từng nút (11_11 mục 5.3).
    let draw
        (context: DrawingContext)
        (tb: Avalonia.Rect)
        (palette: ToolbarPalette)
        (currentTool: ToolKind)
        (canUndo: bool)
        (canRedo: bool)
        (hoveredIndex: int option)
        (pressedIndex: int option)
        (iconScale: int -> float) =

        let backgroundBrush = new SolidColorBrush(palette.Background)
        let borderPen = new Pen(new SolidColorBrush(palette.Border), 1.0)
        let shadowBrush = new SolidColorBrush(palette.Shadow)

        // Bóng đổ mềm (hộp bóng đơn giản, lệch xuống 4px).
        let shadowRect = Avalonia.Rect(tb.X + 2.0, tb.Y + 4.0, tb.Width, tb.Height)
        context.FillRectangle(shadowBrush, shadowRect)
        context.FillRectangle(backgroundBrush, tb)
        context.DrawRectangle(null, borderPen, tb)

        let isHorizontal = tb.Width >= tb.Height

        let drawItem (i: int) (pathOpt: string option) (isActive: bool) (enabled: bool) (label: string) =
            let buttonRect = itemRect tb i
            let cornerRadius = 6.0f
            let isHover = enabled && hoveredIndex = Some i
            let isPressed = enabled && pressedIndex = Some i
            let isDanger = label = "CancelAction"

            // Viền 1px nằm gọn trong nút (lệch 0.5px để nét sắc).
            let drawThinBorder (color: Avalonia.Media.Color) =
                let r = Avalonia.Rect(buttonRect.X + 0.5, buttonRect.Y + 0.5, buttonRect.Width - 1.0, buttonRect.Height - 1.0)
                context.DrawRectangle(null, new Pen(new SolidColorBrush(color), 1.0), r, float cornerRadius, float cornerRadius)

            if isActive && enabled then
                let fill = if isHover then palette.ActiveHoverFill else palette.ActiveFill
                context.FillRectangle(new SolidColorBrush(fill), buttonRect, cornerRadius)

                let borderRect = Avalonia.Rect(buttonRect.X - 1.0, buttonRect.Y - 1.0, buttonRect.Width + 2.0, buttonRect.Height + 2.0)
                let roundedActiveBorderPen = new Pen(new SolidColorBrush(palette.ActiveBorder), 2.0, lineJoin = PenLineJoin.Round)
                context.DrawRectangle(null, roundedActiveBorderPen, borderRect, float cornerRadius, float cornerRadius)
            elif isPressed then
                let fill = if isDanger then palette.DangerPressedFill else palette.PressedFill
                let border = if isDanger then palette.DangerHoverBorder else palette.PressedBorder
                context.FillRectangle(new SolidColorBrush(fill), buttonRect, cornerRadius)
                drawThinBorder border
            elif isHover then
                let fill = if isDanger then palette.DangerHoverFill else palette.HoverFill
                let border = if isDanger then palette.DangerHoverBorder else palette.HoverBorder
                context.FillRectangle(new SolidColorBrush(fill), buttonRect, cornerRadius)
                drawThinBorder border

            match pathOpt with
            | Some pathData ->
                let geometry = StreamGeometry.Parse(pathData)
                // Không log mỗi lần vẽ icon: hover/phóng icon vẽ lại toolbar tới ~60 lần/giây.
                use _transform =
                    // Nút tắt không phóng (11_11 mục 5.3).
                    let scaleFactor = if enabled then iconScale i else 1.0
                    let iconSize = ToolbarVisuals.baseIconSize * scaleFactor
                    let iconOffsetX = buttonRect.Center.X - iconSize / 2.0
                    let iconOffsetY = buttonRect.Center.Y - iconSize / 2.0
                    let scale = iconSize / 32.0
                    let scaleMatrix = Matrix.CreateScale(scale, scale)
                    let translateMatrix = Matrix.CreateTranslation(iconOffsetX, iconOffsetY)
                    context.PushTransform(scaleMatrix * translateMatrix)

                let alpha = if not enabled then 0x66uy else 0xFFuy
                let darkWalnut = Avalonia.Media.Color.FromArgb(alpha, 0x3Duy, 0x2Buy, 0x1Fuy)
                let darkWalnutPen (w: float) = new Pen(new SolidColorBrush(darkWalnut), w, lineCap = PenLineCap.Round, lineJoin = PenLineJoin.Round)
                let whiteHighlightPen (w: float) = new Pen(new SolidColorBrush(Avalonia.Media.Color.FromArgb(alpha, 0xFFuy, 0xFFuy, 0xFFuy)), w, lineCap = PenLineCap.Round)

                match label with
                | "SelectionTool" ->
                    // Khung nét đứt bo tròn 4 góc + 4 nút xoắn tròn xanh bạc hà (#86EFAC)
                    let dashPen = new Pen(new SolidColorBrush(darkWalnut), 1.8, lineCap = PenLineCap.Round, dashStyle = DashStyle.Dash)
                    context.DrawRectangle(null, dashPen, Avalonia.Rect(7.0, 7.0, 18.0, 18.0), 4.0, 4.0)
                    let handleBrush = new SolidColorBrush(Avalonia.Media.Color.FromArgb(alpha, 0x86uy, 0xEFuy, 0xACuy))
                    let handlePen = darkWalnutPen 1.4
                    let pts = [| (7.0, 7.0); (25.0, 7.0); (7.0, 25.0); (25.0, 25.0) |]
                    for (hx, hy) in pts do
                        context.DrawEllipse(handleBrush, handlePen, Avalonia.Point(hx, hy), 2.2, 2.2)

                | "PencilTool" ->
                    // Thân bút đỏ cam (#FF7A70), đầu ngòi gỗ (#FEF3C7), ngòi chì (#3D2B1F), mắt chibi & má hồng (#F472B6)
                    let bodyBrush = new SolidColorBrush(Avalonia.Media.Color.FromArgb(alpha, 0xFFuy, 0x7Auy, 0x70uy))
                    let bodyGeom = StreamGeometry.Parse("M10 11 C 10 8, 12 6, 16 6 C 20 6, 22 8, 22 11 L 22 19 L 10 19 Z")
                    context.DrawGeometry(bodyBrush, darkWalnutPen 1.8, bodyGeom)

                    let woodBrush = new SolidColorBrush(Avalonia.Media.Color.FromArgb(alpha, 0xFEuy, 0xF3uy, 0xC7uy))
                    let woodGeom = StreamGeometry.Parse("M10 19 L 16 26 L 22 19 Z")
                    context.DrawGeometry(woodBrush, darkWalnutPen 1.8, woodGeom)

                    let leadBrush = new SolidColorBrush(darkWalnut)
                    let leadGeom = StreamGeometry.Parse("M14 23.7 L 16 26 L 18 23.7 Z")
                    context.DrawGeometry(leadBrush, null, leadGeom)

                    // Mắt chibi
                    context.DrawEllipse(leadBrush, null, Avalonia.Point(13.5, 12.5), 0.9, 0.9)
                    context.DrawEllipse(leadBrush, null, Avalonia.Point(18.5, 12.5), 0.9, 0.9)
                    // Miệng cười
                    let mouthGeom = StreamGeometry.Parse("M15 14 Q 16 15.2 17 14")
                    context.DrawGeometry(null, darkWalnutPen 0.8, mouthGeom)
                    // Má hồng
                    let blushBrush = new SolidColorBrush(Avalonia.Media.Color.FromArgb(alpha, 0xF4uy, 0x72uy, 0xB6uy))
                    context.DrawEllipse(blushBrush, null, Avalonia.Point(11.5, 14.0), 0.8, 0.8)
                    context.DrawEllipse(blushBrush, null, Avalonia.Point(20.5, 14.0), 0.8, 0.8)

                | "LineTool" ->
                    // Đường thẳng xanh bạc hà (#86EFAC), viền nâu đậm (#3D2B1F), highlight trắng
                    let basePen = new Pen(new SolidColorBrush(Avalonia.Media.Color.FromArgb(alpha, 0x86uy, 0xEFuy, 0xACuy)), 4.8, lineCap = PenLineCap.Round)
                    context.DrawLine(basePen, Avalonia.Point(8.0, 24.0), Avalonia.Point(24.0, 8.0))
                    context.DrawLine(darkWalnutPen 1.8, Avalonia.Point(8.0, 24.0), Avalonia.Point(24.0, 8.0))
                    let whiteBrush = new SolidColorBrush(Avalonia.Media.Color.FromArgb(alpha, 0xFFuy, 0xFFuy, 0xFFuy))
                    context.DrawEllipse(whiteBrush, null, Avalonia.Point(21.0, 11.0), 1.2, 1.2)

                | "ArrowTool" ->
                    // Thân mũi tên uốn lượn vàng bơ (#FDE047), viền nâu hạt dẻ (#3D2B1F), highlight trắng
                    let bodyBrush = new SolidColorBrush(Avalonia.Media.Color.FromArgb(alpha, 0xFDuy, 0xE0uy, 0x47uy))
                    context.DrawGeometry(bodyBrush, darkWalnutPen 1.8, geometry)
                    let highlightGeometry = StreamGeometry.Parse(ToolbarIcons.arrowHighlight)
                    context.DrawGeometry(null, whiteHighlightPen 1.4, highlightGeometry)

                | "RectangleTool" ->
                    // Khung chữ nhật phồng xanh da trời (#7BD5F5), viền nâu (#3D2B1F), highlight cong trắng
                    let puffyPen = new Pen(new SolidColorBrush(Avalonia.Media.Color.FromArgb(alpha, 0x7Buy, 0xD5uy, 0xF5uy)), 4.2, lineCap = PenLineCap.Round, lineJoin = PenLineJoin.Round)
                    context.DrawRectangle(null, puffyPen, Avalonia.Rect(5.0, 7.0, 22.0, 18.0), 6.0, 6.0)
                    context.DrawRectangle(null, darkWalnutPen 1.8, Avalonia.Rect(5.0, 7.0, 22.0, 18.0), 6.0, 6.0)
                    let hlGeom = StreamGeometry.Parse("M8 10 C 8 8, 10 8, 13 8")
                    context.DrawGeometry(null, whiteHighlightPen 1.4, hlGeom)

                | "CircleTool" ->
                    // Bánh donut tròn phồng hồng đào (#F472B6), viền nâu (#3D2B1F), highlight cong trắng
                    let donutPen = new Pen(new SolidColorBrush(Avalonia.Media.Color.FromArgb(alpha, 0xF4uy, 0x72uy, 0xB6uy)), 4.2, lineCap = PenLineCap.Round)
                    context.DrawEllipse(null, donutPen, Avalonia.Point(16.0, 16.0), 10.0, 10.0)
                    context.DrawEllipse(null, darkWalnutPen 1.8, Avalonia.Point(16.0, 16.0), 10.0, 10.0)
                    let hlGeom = StreamGeometry.Parse("M12 9 C 14 7.5, 17 7.5, 19 8.5")
                    context.DrawGeometry(null, whiteHighlightPen 1.4, hlGeom)

                | "MarkerTool" ->
                    // Thân bút dạ quang béo vàng bơ (#FDE047), cổ bút đen, ngòi vát neon (#FACC15), highlight trắng
                    let bodyBrush = new SolidColorBrush(Avalonia.Media.Color.FromArgb(alpha, 0xFDuy, 0xE0uy, 0x47uy))
                    context.DrawGeometry(bodyBrush, darkWalnutPen 1.8, geometry)
                    let neckGeom = StreamGeometry.Parse("M10.5 10.5 L 7.5 13.5 L 5 11 L 8 8 Z")
                    context.DrawGeometry(new SolidColorBrush(darkWalnut), null, neckGeom)
                    let tipBrush = new SolidColorBrush(Avalonia.Media.Color.FromArgb(alpha, 0xFAuy, 0xCCuy, 0x15uy))
                    let tipGeom = StreamGeometry.Parse("M6 10 L 4 12 L 3 10 L 4.5 8.5 Z")
                    context.DrawGeometry(tipBrush, darkWalnutPen 1.2, tipGeom)
                    let hlGeom = StreamGeometry.Parse("M14 11 L 19 16")
                    context.DrawGeometry(null, whiteHighlightPen 1.4, hlGeom)

                | "TextTool" ->
                    // Chữ 'A' béo tròn màu cam đào (#FDBA74), 2 mắt chibi, 2 má hồng xinh (#F472B6)
                    let bodyBrush = new SolidColorBrush(Avalonia.Media.Color.FromArgb(alpha, 0xFDuy, 0xBAuy, 0x74uy))
                    context.DrawGeometry(bodyBrush, darkWalnutPen 1.8, geometry)
                    let darkBrush = new SolidColorBrush(darkWalnut)
                    context.DrawEllipse(darkBrush, null, Avalonia.Point(13.0, 13.0), 0.8, 0.8)
                    context.DrawEllipse(darkBrush, null, Avalonia.Point(19.0, 13.0), 0.8, 0.8)
                    let blushBrush = new SolidColorBrush(Avalonia.Media.Color.FromArgb(alpha, 0xF4uy, 0x72uy, 0xB6uy))
                    context.DrawEllipse(blushBrush, null, Avalonia.Point(11.5, 14.5), 0.7, 0.7)
                    context.DrawEllipse(blushBrush, null, Avalonia.Point(20.5, 14.5), 0.7, 0.7)

                | "PixelateTool" ->
                    // 9 viên kẹo dẻo mosaic tròn góc trong bảng màu pastel kẹo ngọt
                    let blockPen = darkWalnutPen 1.4
                    let colors = [|
                        [| Avalonia.Media.Color.FromArgb(alpha, 0xFFuy, 0x7Auy, 0x70uy); Avalonia.Media.Color.FromArgb(alpha, 0xFDuy, 0xE0uy, 0x47uy); Avalonia.Media.Color.FromArgb(alpha, 0x86uy, 0xEFuy, 0xACuy) |]
                        [| Avalonia.Media.Color.FromArgb(alpha, 0xFDuy, 0xE0uy, 0x47uy); Avalonia.Media.Color.FromArgb(alpha, 0x86uy, 0xEFuy, 0xACuy); Avalonia.Media.Color.FromArgb(alpha, 0x7Buy, 0xD5uy, 0xF5uy) |]
                        [| Avalonia.Media.Color.FromArgb(alpha, 0x86uy, 0xEFuy, 0xACuy); Avalonia.Media.Color.FromArgb(alpha, 0x7Buy, 0xD5uy, 0xF5uy); Avalonia.Media.Color.FromArgb(alpha, 0xFFuy, 0x7Auy, 0x70uy) |]
                    |]
                    let xs = [| 5.0; 13.0; 21.0 |]
                    let ys = [| 5.0; 13.0; 21.0 |]
                    for r in 0 .. 2 do
                        for c in 0 .. 2 do
                            let brush = new SolidColorBrush(colors.[r].[c])
                            context.DrawRectangle(brush, blockPen, Avalonia.Rect(xs.[c], ys.[r], 6.0, 6.0), 2.0, 2.0)

                | "CircleCounterTool" ->
                    // Bong bóng thoại số đếm màu xanh pastel (#BAE6FD), viền nâu, số trắng.
                    let bubbleBrush = new SolidColorBrush(Avalonia.Media.Color.FromArgb(alpha, 0xBAuy, 0xE6uy, 0xF4uy))
                    context.DrawGeometry(bubbleBrush, darkWalnutPen 1.8, geometry)
                    let numPen = new Pen(new SolidColorBrush(Avalonia.Media.Color.FromArgb(alpha, 0xFFuy, 0xFFuy, 0xFFuy)), 1.6, lineCap = PenLineCap.Round)
                    context.DrawLine(numPen, Avalonia.Point(14.0, 13.0), Avalonia.Point(14.0, 19.0))
                    context.DrawLine(numPen, Avalonia.Point(11.0, 16.0), Avalonia.Point(16.0, 16.0))

                | "InvertTool" ->
                    // Nửa tròn âm dương: nửa tối (#3D2B1F) và nửa sáng, hai đốm đối xứng.
                    let darkBrush = new SolidColorBrush(Avalonia.Media.Color.FromArgb(alpha, 0x3Duy, 0x2Buy, 0x1Fuy))
                    context.DrawGeometry(darkBrush, darkWalnutPen 1.8, geometry)
                    let lightBrush = new SolidColorBrush(Avalonia.Media.Color.FromArgb(alpha, 0xFFuy, 0xF4uy, 0xF9uy))
                    context.DrawEllipse(lightBrush, null, Avalonia.Point(16.0, 21.0), 1.5, 1.5)
                    context.DrawEllipse(darkBrush, null, Avalonia.Point(16.0, 11.0), 1.5, 1.5)

                | "IconTool" ->
                    // Thân nhãn dán ngôi sao bo phồng màu vàng bơ (#FDE047), viền nâu (#3D2B1F)
                    let starBrush = new SolidColorBrush(Avalonia.Media.Color.FromArgb(alpha, 0xFDuy, 0xE0uy, 0x47uy))
                    context.DrawGeometry(starBrush, darkWalnutPen 1.8, geometry)

                    // Góc bóc nhãn dán hé ra (Peel Corner) màu hồng pastel (#F472B6)
                    let peelBrush = new SolidColorBrush(Avalonia.Media.Color.FromArgb(alpha, 0xF4uy, 0x72uy, 0xB6uy))
                    let peelGeom = StreamGeometry.Parse(ToolbarIcons.stickerPeelCorner)
                    context.DrawGeometry(peelBrush, darkWalnutPen 1.6, peelGeom)

                    // Khuôn mặt Kawaii (2 mắt chấm + miệng cười)
                    let darkBrush = new SolidColorBrush(darkWalnut)
                    context.DrawEllipse(darkBrush, null, Avalonia.Point(13.0, 14.0), 0.9, 0.9)
                    context.DrawEllipse(darkBrush, null, Avalonia.Point(18.0, 14.0), 0.9, 0.9)
                    let smileGeom = StreamGeometry.Parse("M 14.2 16 Q 15.5 17.2 16.8 16")
                    context.DrawGeometry(null, darkWalnutPen 0.8, smileGeom)

                    // Vệt sáng phản chiếu góc trên bên trái
                    let whiteBrush = new SolidColorBrush(Avalonia.Media.Color.FromArgb(alpha, 0xFFuy, 0xFFuy, 0xFFuy))
                    context.DrawEllipse(whiteBrush, null, Avalonia.Point(15.0, 8.5), 1.1, 1.1)

                | "UndoAction" ->
                    // Mũi tên cong móng ngựa tím pastel (#C4B5FD), viền nâu, highlight trắng
                    let bodyBrush = new SolidColorBrush(Avalonia.Media.Color.FromArgb(alpha, 0xC4uy, 0xB5uy, 0xFDuy))
                    context.DrawGeometry(bodyBrush, darkWalnutPen 1.8, geometry)
                    let hlGeom = StreamGeometry.Parse("M8 14 L 11 11.5")
                    context.DrawGeometry(null, whiteHighlightPen 1.2, hlGeom)

                | "RedoAction" ->
                    // Mũi tên cong hướng phải tím pastel (#C4B5FD), viền nâu, highlight trắng
                    let bodyBrush = new SolidColorBrush(Avalonia.Media.Color.FromArgb(alpha, 0xC4uy, 0xB5uy, 0xFDuy))
                    context.DrawGeometry(bodyBrush, darkWalnutPen 1.8, geometry)
                    let hlGeom = StreamGeometry.Parse("M24 14 L 21 11.5")
                    context.DrawGeometry(null, whiteHighlightPen 1.2, hlGeom)

                | "CopyAction" ->
                    // Hai tờ giấy bo góc kẹp nhau: giấy sau vàng bơ (#FEF9C3), giấy trước kem sáng (#FFFDF9), vạch text vàng
                    let backBrush = new SolidColorBrush(Avalonia.Media.Color.FromArgb(alpha, 0xFEuy, 0xF9uy, 0xC3uy))
                    context.DrawRectangle(backBrush, darkWalnutPen 1.8, Avalonia.Rect(6.0, 6.0, 14.0, 16.0), 3.0, 3.0)
                    let frontBrush = new SolidColorBrush(Avalonia.Media.Color.FromArgb(alpha, 0xFFuy, 0xFDuy, 0xF9uy))
                    context.DrawRectangle(frontBrush, darkWalnutPen 1.8, Avalonia.Rect(12.0, 10.0, 14.0, 16.0), 3.0, 3.0)
                    let linePen = new Pen(new SolidColorBrush(Avalonia.Media.Color.FromArgb(alpha, 0xFDuy, 0xE0uy, 0x47uy)), 1.8, lineCap = PenLineCap.Round)
                    context.DrawLine(linePen, Avalonia.Point(16.0, 15.0), Avalonia.Point(22.0, 15.0))
                    context.DrawLine(linePen, Avalonia.Point(16.0, 19.0), Avalonia.Point(22.0, 19.0))

                | "SaveAction" ->
                    // Đĩa mềm Kawaii xanh bạc hà (#86EFAC), cửa kim loại trắng, khe trượt xanh rừng (#15803D), nhãn dán kem
                    let forestColor = Avalonia.Media.Color.FromArgb(alpha, 0x15uy, 0x80uy, 0x3Duy)
                    let outlinePen = new Pen(new SolidColorBrush(forestColor), 1.8, lineCap = PenLineCap.Round, lineJoin = PenLineJoin.Round)
                    let innerPen = new Pen(new SolidColorBrush(forestColor), 1.4, lineCap = PenLineCap.Round, lineJoin = PenLineJoin.Round)

                    let bodyBrush = new SolidColorBrush(Avalonia.Media.Color.FromArgb(alpha, 0x86uy, 0xEFuy, 0xACuy))
                    context.DrawRectangle(bodyBrush, outlinePen, Avalonia.Rect(5.0, 5.0, 22.0, 22.0), 4.0, 4.0)

                    let sliderBrush = new SolidColorBrush(Avalonia.Media.Color.FromArgb(alpha, 0xFFuy, 0xFFuy, 0xFFuy))
                    context.DrawRectangle(sliderBrush, innerPen, Avalonia.Rect(10.0, 5.0, 12.0, 8.0), 1.5, 1.5)

                    let notchBrush = new SolidColorBrush(forestColor)
                    context.FillRectangle(notchBrush, Avalonia.Rect(17.0, 6.5, 3.0, 5.0))

                    let labelBrush = new SolidColorBrush(Avalonia.Media.Color.FromArgb(alpha, 0xFFuy, 0xFDuy, 0xF9uy))
                    context.DrawRectangle(labelBrush, innerPen, Avalonia.Rect(9.0, 16.0, 14.0, 11.0), 1.5, 1.5)

                    let decoPen = new Pen(new SolidColorBrush(Avalonia.Media.Color.FromArgb(alpha, 0x86uy, 0xEFuy, 0xACuy)), 1.4, lineCap = PenLineCap.Round)
                    context.DrawLine(decoPen, Avalonia.Point(12.0, 19.0), Avalonia.Point(20.0, 19.0))
                    context.DrawLine(decoPen, Avalonia.Point(12.0, 22.0), Avalonia.Point(20.0, 22.0))

                | "PinAction" ->
                    // Ghim giấy Kawaii: thân ghim xanh da trời (#7BD5F5), đầu kim loại xám (#94A3B8),
                    // viền nâu (#3D2B1F), mắt chibi + miệng cười (pin.svg).
                    let headBrush = new SolidColorBrush(Avalonia.Media.Color.FromArgb(alpha, 0x7Buy, 0xD5uy, 0xF5uy))
                    context.DrawGeometry(headBrush, darkWalnutPen 1.8, geometry)

                    let tipBrush = new SolidColorBrush(Avalonia.Media.Color.FromArgb(alpha, 0x94uy, 0xA3uy, 0xB8uy))
                    let tipGeom = StreamGeometry.Parse(ToolbarIcons.pinTip)
                    context.DrawGeometry(tipBrush, darkWalnutPen 1.4, tipGeom)

                    let darkBrush = new SolidColorBrush(darkWalnut)
                    context.DrawEllipse(darkBrush, null, Avalonia.Point(14.0, 17.0), 0.9, 0.9)
                    context.DrawEllipse(darkBrush, null, Avalonia.Point(18.0, 17.0), 0.9, 0.9)
                    let mouthGeom = StreamGeometry.Parse(ToolbarIcons.pinMouth)
                    context.DrawGeometry(null, darkWalnutPen 0.8, mouthGeom)

                | "CancelAction" ->
                    // Dấu X phồng béo đỏ dâu tây (#FB7185), viền nâu (#3D2B1F), highlight trắng
                    let xBrush = new SolidColorBrush(Avalonia.Media.Color.FromArgb(alpha, 0xFBuy, 0x71uy, 0x85uy))
                    context.DrawGeometry(xBrush, darkWalnutPen 1.8, geometry)
                    let whiteBrush = new SolidColorBrush(Avalonia.Media.Color.FromArgb(alpha, 0xFFuy, 0xFFuy, 0xFFuy))
                    context.DrawEllipse(whiteBrush, null, Avalonia.Point(16.0, 14.0), 1.2, 1.2)

                | _ ->
                    let iconColor =
                        if not enabled then
                            Avalonia.Media.Color.FromArgb(0x66uy, 0x94uy, 0xA3uy, 0xB8uy)
                        elif isActive then
                            palette.ActiveIcon
                        else
                            ToolbarIcons.defaultIconColor

                    let fillBrush = new SolidColorBrush(Avalonia.Media.Color.FromArgb(0xCCuy, iconColor.R, iconColor.G, iconColor.B))
                    let strokePen = new Pen(new SolidColorBrush(Avalonia.Media.Color.FromArgb(0xE6uy, iconColor.R, iconColor.G, iconColor.B)), 1.5)
                    context.DrawGeometry(fillBrush, strokePen, geometry)
            | None ->
                FShotLog.write (sprintf "[Toolbar] No icon path for %s" label)

        // Vẽ separator giữa 2 nhóm.
        let separatorThickness = 1.0
        let toolSpan = float toolCount * toolbarButtonSize + float (toolCount - 1) * toolbarGap
        let sepOffset = toolSpan + groupGap
        let sepColor = palette.Separator
        let sepBrush = new SolidColorBrush(sepColor)
        let sepLength = toolbarButtonSize + toolbarPadding * 2.0 - 8.0
        if isHorizontal then
            let sepX = tb.X + toolbarPadding + sepOffset
            let sepY = tb.Y + (tb.Height - sepLength) / 2.0
            context.FillRectangle(sepBrush, Avalonia.Rect(sepX, sepY, separatorThickness, sepLength))
        else
            let sepX = tb.X + (tb.Width - sepLength) / 2.0
            let sepY = tb.Y + toolbarPadding + sepOffset
            context.FillRectangle(sepBrush, Avalonia.Rect(sepX, sepY, sepLength, separatorThickness))

        tools
        |> List.iteri (fun i tool ->
            let isActive = currentTool = tool
            drawItem i (ToolbarIcons.pathFor tool) isActive true (string tool)
        )

        actions
        |> List.iteri (fun i action ->
            let enabled =
                match action with
                | UndoAction -> canUndo
                | RedoAction -> canRedo
                | _ -> true
            drawItem (toolCount + i) (ToolbarIcons.actionPathFor action) false enabled (string action)
        )

/// Hàm chuyển đổi tọa độ thuần (tự hiệu chuẩn 3 tầng) dùng chung cho `CaptureCanvas` và regression test.
/// Xem docs/MultiMonitor_ScreenPicker_And_PerScreen_DPI_Design.md, mục 4.3.
module CaptureCanvasCoords =

    let toVirtualPoint
        (virtualBounds: FShot.Core.Geometry.Rect)
        (viewWidth: float)
        (viewHeight: float)
        (controlPoint: Avalonia.Point)
        : FShot.Core.Geometry.Point =
        let scaleX = if viewWidth > 0.0 && virtualBounds.Width > 0.0 then virtualBounds.Width / viewWidth else 1.0
        let scaleY = if viewHeight > 0.0 && virtualBounds.Height > 0.0 then virtualBounds.Height / viewHeight else 1.0
        {
            X = virtualBounds.X + float controlPoint.X * scaleX
            Y = virtualBounds.Y + float controlPoint.Y * scaleY
        }

    let toControlPoint
        (virtualBounds: FShot.Core.Geometry.Rect)
        (viewWidth: float)
        (viewHeight: float)
        (virtualPoint: FShot.Core.Geometry.Point)
        : FShot.Core.Geometry.Point =
        let scaleX = if viewWidth > 0.0 && virtualBounds.Width > 0.0 then viewWidth / virtualBounds.Width else 1.0
        let scaleY = if viewHeight > 0.0 && virtualBounds.Height > 0.0 then viewHeight / virtualBounds.Height else 1.0
        {
            X = (virtualPoint.X - virtualBounds.X) * scaleX
            Y = (virtualPoint.Y - virtualBounds.Y) * scaleY
        }

    let toControlRect
        (virtualBounds: FShot.Core.Geometry.Rect)
        (viewWidth: float)
        (viewHeight: float)
        (virtualRect: FShot.Core.Geometry.Rect)
        : FShot.Core.Geometry.Rect =
        let scaleX = if viewWidth > 0.0 && virtualBounds.Width > 0.0 then viewWidth / virtualBounds.Width else 1.0
        let scaleY = if viewHeight > 0.0 && virtualBounds.Height > 0.0 then viewHeight / virtualBounds.Height else 1.0
        {
            X = (virtualRect.X - virtualBounds.X) * scaleX
            Y = (virtualRect.Y - virtualBounds.Y) * scaleY
            Width = virtualRect.Width * scaleX
            Height = virtualRect.Height * scaleY
        }

    /// Tính `PixelPoint` của `PinWindow` từ gốc màn hình và tọa độ control-local DIP.
    /// macOS: `VirtualBounds.TopLeft + localDip` (scale = 1.0).
    let pinPosition
        (virtualBounds: FShot.Core.Geometry.Rect)
        (scaleFactor: float)
        (isMacOS: bool)
        (localTopLeft: FShot.Core.Geometry.Point)
        : Avalonia.PixelPoint =
        if isMacOS then
            Avalonia.PixelPoint(
                int (Math.Round (virtualBounds.X + localTopLeft.X)),
                int (Math.Round (virtualBounds.Y + localTopLeft.Y))
            )
        else
            Avalonia.PixelPoint(
                int (Math.Round (virtualBounds.X * scaleFactor + localTopLeft.X * scaleFactor)),
                int (Math.Round (virtualBounds.Y * scaleFactor + localTopLeft.Y * scaleFactor))
            )

/// Helper vẽ preview Pencil trong UI layer.
module PencilPreview =

    /// Chuyển điểm domain sang Avalonia Point tại tọa độ control-local DIP.
    let private toAvPoint (toControl: FShot.Core.Geometry.Point -> FShot.Core.Geometry.Point) (p: FShot.Core.Geometry.Point) =
        let c = toControl p
        Avalonia.Point(c.X, c.Y)

    /// Tạo StreamGeometry cho nét Pencil đã làm mịn bằng đường cong bậc hai.
    let buildGeometry
        (toControl: FShot.Core.Geometry.Point -> FShot.Core.Geometry.Point)
        (strokeWidth: float)
        (points: FShot.Core.Geometry.Point list)
        : Geometry option =
        let minDistance = max (strokeWidth * 0.25) 0.5
        let simplified = PathSmoothing.simplifyPoints minDistance points
        let segments = PathSmoothing.toQuadraticSegments simplified

        if List.isEmpty segments then
            None
        else
            let geometry = new StreamGeometry()
            use context = geometry.Open()
            let (start, ctrl, target) = List.head segments
            context.BeginFigure(toAvPoint toControl start, false)
            context.QuadraticBezierTo(toAvPoint toControl ctrl, toAvPoint toControl target) |> ignore

            for (_, c, e) in List.tail segments do
                context.QuadraticBezierTo(toAvPoint toControl c, toAvPoint toControl e) |> ignore

            context.EndFigure(false)
            Some (geometry :> Geometry)

/// Custom control vẽ overlay và chuyển input đến OverlayState.
/// Trong PoC này dùng WriteableBitmap để hiển thị screenshot.
/// Selection và annotations được vẽ bằng Avalonia DrawingContext.
/// Xem tài liệu 11_03_OverlayWindow.md, 11_05_InputHandling.md và 11_09_OverlayStateIntegration.md.
type CaptureCanvas() as this =
    inherit Control()

    do
        this.Focusable <- true
        this.Cursor <- new Avalonia.Input.Cursor(StandardCursorType.Cross)

    let mutable captureResult: CaptureResult option = None
    let mutable cachedBitmap: WriteableBitmap option = None
    let mutable overlayState: OverlayState option = None
    let mutable textBox: TextBox option = None
    // Cờ chặn re-entry: tránh bật chồng nhiều Save dialog khi người dùng bấm Save liên tục (FS0039).
    let mutable exportInProgress = false

    let mutable frameCount = 0
    let mutable lastFpsUpdate = Stopwatch.GetTimestamp()
    let mutable currentFps = 0.0
    let mutable lastFrameTimeMs = 0.0
    let mutable averageFrameTimeMs = 0.0

    // Bộ đệm phím số và chỉ báo kích thước (FR-ANN-13/14, FR-TB-07).
    let mutable numericBuffer = ""
    let mutable numericBufferGeneration = 0
    let mutable sizeIndicatorText: string option = None
    let mutable sizeIndicatorGeneration = 0
    let mutable sizeIndicatorPosition: Avalonia.Point option = None

    // Con trỏ chuột (11_11, mục 4.2): tạo sẵn từng loại một lần, chỉ gán lại khi loại thay đổi.
    let cursorCache = System.Collections.Generic.Dictionary<CursorKind, Avalonia.Input.Cursor>()
    let mutable currentCursorKind = CrossCursor

    let cursorFor (kind: CursorKind) : Avalonia.Input.Cursor =
        match cursorCache.TryGetValue kind with
        | true, cursor -> cursor
        | _ ->
            let cursorType =
                match kind with
                | CrossCursor -> StandardCursorType.Cross
                | MoveCursor -> StandardCursorType.SizeAll
                | HandCursor -> StandardCursorType.Hand
                | ArrowCursor -> StandardCursorType.Arrow
                | TopLeftCornerCursor -> StandardCursorType.TopLeftCorner
                | TopRightCornerCursor -> StandardCursorType.TopRightCorner
                | NorthSouthCursor -> StandardCursorType.SizeNorthSouth
                | WestEastCursor -> StandardCursorType.SizeWestEast
            let cursor = new Avalonia.Input.Cursor(cursorType)
            cursorCache[kind] <- cursor
            cursor

    // Hover / nhấn / phóng icon trên toolbar (11_11, mục 3 và 5.3). Trạng thái thuần hiển thị, không thuộc OverlayState.
    let mutable hoveredIndex: int option = None
    let mutable pressedIndex: int option = None
    let iconScales: float[] = Array.create Toolbar.totalItemCount 1.0
    /// Chuyển động đang chạy của từng nút: (giá trị đầu, giá trị đích, mốc bắt đầu, thời lượng ms, đường cong).
    let iconAnims: (float * float * int64 * float * Easing) option[] = Array.create Toolbar.totalItemCount None
    /// Bộ hẹn giờ khung hình: chỉ chạy khi có icon đang chuyển động, tự dừng khi xong.
    let mutable frameTimer: DispatcherTimer option = None
    /// Bảng màu toolbar, tính lại khi màu cấu hình thay đổi.
    let mutable paletteCache: (FShot.Core.Geometry.Color * FShot.Core.Geometry.Color * ToolbarPalette) option = None

    let elapsedMsSince (start: int64) (now: int64) =
        float (now - start) * 1000.0 / float Stopwatch.Frequency

    // Tooltip gợi ý phím tắt (11_11, mục 6).
    /// Nút đang dưới chuột (kể cả nút tắt) — ứng viên hiện tooltip.
    let mutable tooltipCandidate: int option = None
    /// Nút đang hiện tooltip.
    let mutable tooltipIndex: int option = None
    /// Tăng mỗi lần ẩn/đổi ứng viên để huỷ các lần hẹn giờ hiện tooltip cũ.
    let mutable tooltipGeneration = 0
    /// Thời điểm tooltip ẩn gần nhất (dùng cho chế độ "warm").
    let mutable tooltipHiddenAt = 0L

    /// Sự kiện khi state thay đổi.
    let stateChanged = Event<unit>()
    member this.StateChanged = stateChanged.Publish

    /// Đặt dữ liệu capture để vẽ.
    /// Tạo WriteableBitmap một lần và cache lại để tránh tạo lại mỗi frame.
    /// Lưu ý: phải gọi InvalidateVisual trên UI thread.
    member this.SetCaptureResult(result: CaptureResult) =
        FShotLog.write (sprintf "[CaptureCanvas] SetCaptureResult: %dx%d" result.Width result.Height)

        cachedBitmap |> Option.iter (fun b ->
            try b.Dispose() with _ -> ()
        )
        cachedBitmap <- None
        captureResult <- Some result

        cachedBitmap <- Some (this.CreateBitmap(result))

        // InvalidateVisual phải chạy trên UI thread.
        Avalonia.Threading.Dispatcher.UIThread.Post(fun () ->
            this.InvalidateVisual()
            FShotLog.write "[CaptureCanvas] InvalidateVisual posted to UI thread"
        )

    /// Đặt OverlayState để control dùng làm single source of truth.
    /// Phải gọi sau khi đã có CaptureResult.
    member this.SetOverlayState(state: OverlayState) =
        FShotLog.write "[CaptureCanvas] SetOverlayState"
        overlayState <- Some state
        Avalonia.Threading.Dispatcher.UIThread.Post(fun () ->
            this.InvalidateVisual()
            stateChanged.Trigger()
        )

    /// Lấy vùng chọn hiện tại từ OverlayState.
    member this.Selection =
        overlayState |> Option.map (fun s -> s.Selection) |> Option.defaultValue Selection.Empty

    /// FPS hiện tại (tính từ số lần render mỗi giây).
    member this.CurrentFps = currentFps

    /// Thời gian render frame gần nhất (ms).
    member this.LastFrameTimeMs = lastFrameTimeMs

    /// Thời gian render frame trung bình (ms).
    member this.AverageFrameTimeMs = averageFrameTimeMs

    /// Đặt lại toàn bộ state.
    member this.Reset() =
        overlayState <-
            overlayState
            |> Option.map (fun s -> { s with Selection = Selection.Empty })
        this.InvalidateVisual()

    /// Chuyển tọa độ pointer sang Virtual Screen space theo mô hình tự hiệu chuẩn 3 tầng:
    ///   x_virt = X0 + x_ctrl * (W_virt / W_view)
    ///   y_virt = Y0 + y_ctrl * (H_virt / H_view)
    /// Dùng capture bounds thay vì window position vì Avalonia Window.Position có thể chưa cập nhật
    /// sau khi di chuyển window bằng Win32 SetWindowPos.
    member private this.ToVirtualPoint(e: PointerEventArgs) =
        let pos = e.GetPosition(this)
        let offset =
            match captureResult with
            | Some result -> result.VirtualBounds
            | None -> { X = 0.0; Y = 0.0; Width = 0.0; Height = 0.0 }

        let point = CaptureCanvasCoords.toVirtualPoint offset this.Bounds.Width this.Bounds.Height pos
        FShotLog.write (sprintf "[CaptureCanvas] ToVirtualPoint: control=(%.1f,%.1f) captureOffset=(%.1f,%.1f) view=(%.1f,%.1f) virtual=(%.1f,%.1f)" pos.X pos.Y offset.X offset.Y this.Bounds.Width this.Bounds.Height point.X point.Y)
        point

    /// Chuyển tọa độ Virtual Screen sang tọa độ control-local DIP (0..viewW, 0..viewH):
    ///   x_ctrl = (x_virt - X0) * (W_view / W_virt)
    ///   y_ctrl = (y_virt - Y0) * (H_view / H_virt)
    /// Dùng cho vẽ UI (selection, toolbar, dimming) trong per-screen overlay.
    member private this.ToControlPoint(virtualPoint: Point) =
        let offset =
            match captureResult with
            | Some result -> result.VirtualBounds
            | None -> { X = 0.0; Y = 0.0; Width = 0.0; Height = 0.0 }
        CaptureCanvasCoords.toControlPoint offset this.Bounds.Width this.Bounds.Height virtualPoint

    /// Chuyển Rect từ Virtual Screen sang control-local DIP (0..viewW, 0..viewH).
    member private this.ToControlRect(virtualRect: Rect) =
        let offset =
            match captureResult with
            | Some result -> result.VirtualBounds
            | None -> { X = 0.0; Y = 0.0; Width = 0.0; Height = 0.0 }
        CaptureCanvasCoords.toControlRect offset this.Bounds.Width this.Bounds.Height virtualRect

    /// Chuyển KeyEventArgs sang chuỗi key dùng trong OverlayEvent.
    /// Format: "Ctrl+Shift+KeyName".
    /// Xem 11_09_OverlayStateIntegration.md, mục 4.2.
    member private this.ToKeyString(e: KeyEventArgs) : string =
        let modifiers = ResizeArray<string>()
        if e.KeyModifiers.HasFlag(KeyModifiers.Control) then modifiers.Add("Ctrl")
        if e.KeyModifiers.HasFlag(KeyModifiers.Shift) then modifiers.Add("Shift")
        if e.KeyModifiers.HasFlag(KeyModifiers.Alt) then modifiers.Add("Alt")

        let keyName = e.Key.ToString()

        if modifiers.Count = 0 then
            keyName
        else
            String.Join("+", modifiers) + "+" + keyName

    /// Đóng cửa sổ overlay (dùng chung cho CloseOverlay và RequestPin).
    member private this.CloseOverlayWindow() =
        FShotLog.write "[CaptureCanvas] closing overlay window"
        this.HideTextInput()

        let winOpt =
            match TopLevel.GetTopLevel(this) with
            | :? Window as w -> Some w
            | _ ->
                match this.VisualRoot with
                | :? Window as w -> Some w
                | _ ->
                    match Application.Current.ApplicationLifetime with
                    | :? IClassicDesktopStyleApplicationLifetime as desktop ->
                        Option.ofObj desktop.MainWindow
                    | _ -> None

        match winOpt with
        | Some w ->
            FShotLog.write (sprintf "[CaptureCanvas] Found window (%s), invoking Close()..." (w.GetType().Name))
            Dispatcher.UIThread.Post(fun () ->
                try
                    // Thông báo hủy nếu đang ở chế độ daemon trước khi đóng overlay.
                    CaptureCanvasEvents.TriggerAbortRequested()
                    w.Close()
                with ex ->
                    FShotLog.writeEx "Failed to close overlay window" ex
            )
        | None ->
            FShotLog.write "[CaptureCanvas] Could not find Window to close! Invoking desktop shutdown."
            match Application.Current.ApplicationLifetime with
            | :? IClassicDesktopStyleApplicationLifetime as desktop ->
                Dispatcher.UIThread.Post(fun () -> desktop.Shutdown())
            | _ -> ()

    /// Thực thi các commands trả về từ OverlayState.
    member private this.ExecuteCommands(commands: OverlayCommand list) =
        for cmd in commands do
            match cmd with
            | CloseOverlay ->
                FShotLog.write "[CaptureCanvas] CloseOverlay command: closing overlay window"
                this.CloseOverlayWindow()
            | RequestPin ->
                FShotLog.write "[CaptureCanvas] RequestPin command: pinning selection as PinWindow"
                this.ExecutePin()
            | StartExport target ->
                FShotLog.write (sprintf "[CaptureCanvas] StartExport command: %A" target)
                this.ExecuteStartExport(target)
            | ShowTextInput position ->
                FShotLog.write (sprintf "[CaptureCanvas] ShowTextInput command at %A" position)
                this.ShowTextInput(position)
            | HideTextInput ->
                FShotLog.write "[CaptureCanvas] HideTextInput command"
                this.HideTextInput()

    /// Tìm cửa sổ overlay cha (CaptureOverlayWindow) đang chứa canvas này.
    /// Dùng để tạm hạ Topmost + ẩn trước khi mở Save dialog trên KDE Wayland (FS0039).
    member private this.OverlayWindow() : Window option =
        match TopLevel.GetTopLevel(this) with
        | :? Window as w -> Some w
        | _ ->
            match this.VisualRoot with
            | :? Window as w -> Some w
            | _ -> None

    /// Thực hiện xuất ảnh: Save mở SaveFileDialog hoặc lưu tức thì, Copy đưa bitmap vào Clipboard.
    /// Chạy async để không block UI thread; sau khi xong dispatch ExportCompleted.
    /// FS0039: chặn re-entry để không bật chồng nhiều Save dialog khi người dùng bấm liên tục.
    member private this.ExecuteStartExport(target: ExportTarget) =
        if exportInProgress then
            FShotLog.write "[CaptureCanvas] Export already in progress; ignoring duplicate Save request"
        else
            exportInProgress <- true
            this.ExecuteStartExportCore(target)

    member private this.ExecuteStartExportCore(target: ExportTarget) =
        let topLevel =
            match this.VisualRoot with
            | :? TopLevel as tl -> Some tl
            | _ ->
                match TopLevel.GetTopLevel(this) with
                | null -> None
                | tl -> Some tl

        match captureResult, overlayState, topLevel with
        | Some result, Some state, Some tl ->
            let runExport = async {
                try
                    FShotLog.write (sprintf "[CaptureCanvas] Starting export: target=%A, selection=%A" target state.Selection.Bounds)
                    use exportBitmap = SceneComposer.renderExport result state.Selection (committedAnnotations state)
                    FShotLog.write (sprintf "[CaptureCanvas] exportBitmap rendered: %dx%d" exportBitmap.Width exportBitmap.Height)

                    let defaultFolder =
                        let pictures = PlatformRuntime.current().Paths.GetDefaultPicturesDir()
                        if String.IsNullOrWhiteSpace pictures then
                            Environment.GetFolderPath(Environment.SpecialFolder.Desktop)
                        else
                            Path.Combine(pictures, "Screenshots")

                    // Ghi exportBitmap ra đĩa theo định dạng cấu hình, tạo thư mục cha nếu cần.
                    let writeToPath (resolvedPath: string) =
                        let dir = Path.GetDirectoryName(resolvedPath)
                        if not (String.IsNullOrEmpty dir) && not (Directory.Exists dir) then
                            Directory.CreateDirectory(dir) |> ignore
                        let format =
                            if resolvedPath.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase) ||
                               resolvedPath.EndsWith(".jpeg", StringComparison.OrdinalIgnoreCase) then
                                SKEncodedImageFormat.Jpeg
                            else
                                SKEncodedImageFormat.Png
                        let quality = state.Config.SaveOptions.NormalizedJpegQuality
                        use data = exportBitmap.Encode(format, quality)
                        use stream = File.Create(resolvedPath)
                        data.SaveTo(stream)
                        stream.Flush()
                        resolvedPath

                    // Sau khi lưu thành công: copy đường dẫn vào clipboard nếu CopyPathAfterSave (FR-OUT-08).
                    let afterSave (resolvedPath: string) =
                        FShotLog.write (sprintf "[CaptureCanvas] Saved to %s" resolvedPath)
                        if state.Config.CopyPathAfterSave then
                            let copyResult = PlatformRuntime.current().Clipboard.SetTextAsync(resolvedPath) |> Async.RunSynchronously
                            FShotLog.write (sprintf "[CaptureCanvas] Copy path after save: %A" copyResult)
                        CaptureCanvasEvents.TriggerExportCompleted(Saved resolvedPath)
                        this.Dispatch(ExportCompleted true)

                    match target with
                    | SaveToFile (Some specifiedPath) ->
                        // Lưu tức thì không hiện dialog khi đường dẫn đã được chỉ định (FR-OUT-02)
                        let resolvedPath = state.Config.SaveOptions.ResolveSavePath(Some specifiedPath, defaultFolder, DateTime.Now)
                        afterSave (writeToPath resolvedPath)

                    | SaveToFile None ->
                        // Nếu config đã có sẵn Path cố định thì lưu tức thì (FR-OUT-02)
                        match state.Config.SaveOptions.Path with
                        | Some configuredPath when not (String.IsNullOrWhiteSpace configuredPath) ->
                            let resolvedPath = state.Config.SaveOptions.ResolveSavePath(Some configuredPath, defaultFolder, DateTime.Now)
                            afterSave (writeToPath resolvedPath)

                        | _ ->
                            // Fallback Save As Dialog (FR-OUT-04)
                            // FS0039: KDE Wayland — hạ Topmost + ẩn tạm overlay để hộp thoại Save nổi lên trên cùng.
                            let overlayWin = this.OverlayWindow()
                            let restoreOverlay () =
                                overlayWin |> Option.iter (fun w ->
                                    w.Topmost <- true
                                    w.IsVisible <- true
                                    w.Activate() |> ignore)
                            overlayWin |> Option.iter (fun w ->
                                w.Topmost <- false
                                w.IsVisible <- false)

                            let options = FilePickerSaveOptions()
                            let suggestedName = state.Config.SaveOptions.ResolveFileName(DateTime.Now)
                            options.SuggestedFileName <- suggestedName

                            let defaultPictures = PlatformRuntime.current().Paths.GetDefaultPicturesDir()
                            if not (String.IsNullOrWhiteSpace defaultPictures) && Directory.Exists defaultPictures then
                                let! folder = tl.StorageProvider.TryGetFolderFromPathAsync(defaultPictures) |> Async.AwaitTask
                                if not (isNull folder) then
                                    options.SuggestedStartLocation <- folder

                            let pngType = FilePickerFileType("PNG Image (*.png)")
                            pngType.Patterns <- ResizeArray[ "*.png" ]
                            let jpgType = FilePickerFileType("JPEG Image (*.jpg; *.jpeg)")
                            jpgType.Patterns <- ResizeArray[ "*.jpg"; "*.jpeg" ]
                            options.FileTypeChoices <- ResizeArray[ pngType; jpgType ]

                            let! file = tl.StorageProvider.SaveFilePickerAsync(options) |> Async.AwaitTask
                            match file with
                            | null ->
                                FShotLog.write "[CaptureCanvas] Save cancelled by user"
                                // FS0039: hủy hộp thoại — hiện lại overlay + vùng chọn cũ để vẽ tiếp.
                                restoreOverlay ()
                                this.Dispatch(ExportCompleted false)
                            | f ->
                                let localPath =
                                    match f.TryGetLocalPath() with
                                    | null | "" ->
                                        if f.Path.IsFile then f.Path.LocalPath else f.Path.ToString()
                                    | p -> p
                                // FS0039: lưu xong — hiện lại overlay (nếu CloseAfterExport=false) rồi đóng/ở lại theo config.
                                restoreOverlay ()
                                afterSave (writeToPath localPath)

                    | CopyToClipboard ->
                        use data = exportBitmap.Encode(SKEncodedImageFormat.Png, 100)
                        let pngBytes = data.ToArray()

                        let copyResult = PlatformRuntime.current().Clipboard.SetImagePngAsync(pngBytes, None) |> Async.RunSynchronously
                        FShotLog.write (sprintf "[CaptureCanvas] Clipboard copy result: %A" copyResult)

                        match copyResult with
                        | Error err ->
                            FShotLog.write (sprintf "[CaptureCanvas] Copy to clipboard FAILED: %A" err)
                            CaptureCanvasEvents.TriggerExportCompleted(Failed)
                            this.Dispatch(ExportCompleted false)
                        | Ok () ->
                            // Tự động lưu file sau khi copy nếu SaveAfterCopy (FR-OUT-07).
                            if state.Config.SaveAfterCopy then
                                let resolvedPath = state.Config.SaveOptions.ResolveSavePath(state.Config.SaveOptions.Path, defaultFolder, DateTime.Now)
                                let savedPath = writeToPath resolvedPath
                                FShotLog.write (sprintf "[CaptureCanvas] Auto-save after copy: %s" savedPath)
                                if state.Config.CopyPathAfterSave then
                                    PlatformRuntime.current().Clipboard.SetTextAsync(savedPath) |> Async.RunSynchronously |> ignore

                            FShotLog.write "[CaptureCanvas] Copy completed successfully, dispatching ExportCompleted true"
                            CaptureCanvasEvents.TriggerExportCompleted(Copied)
                            this.Dispatch(ExportCompleted true)

                    | OpenWithDefaultApp _ ->
                        // Mở ảnh bằng ứng dụng mặc định (FR-OUT-11, FR-SH-017).
                        // Render ra file tạm %TEMP%\FShot\temp_view.png rồi Process.Start với UseShellExecute.
                        let tempDir = Path.Combine(Path.GetTempPath(), "FShot")
                        if not (Directory.Exists tempDir) then
                            Directory.CreateDirectory(tempDir) |> ignore
                        let tempFile = Path.Combine(tempDir, "temp_view.png")
                        use data = exportBitmap.Encode(SKEncodedImageFormat.Png, 100)
                        use stream = File.Create(tempFile)
                        data.SaveTo(stream)
                        stream.Flush()
                        FShotLog.write (sprintf "[CaptureCanvas] Open with external app: %s" tempFile)
                        try
                            let psi = ProcessStartInfo(tempFile)
                            psi.UseShellExecute <- true
                            Process.Start(psi) |> ignore
                            this.Dispatch(ExportCompleted true)
                        with ex ->
                            FShotLog.writeEx "[CaptureCanvas] Failed to open external app" ex
                            this.Dispatch(ExportCompleted false)

                    | _ ->
                        FShotLog.write (sprintf "[CaptureCanvas] Unsupported export target: %A" target)
                        this.Dispatch(ExportCompleted false)

                    exportInProgress <- false
                with ex ->
                    FShotLog.writeEx "[CaptureCanvas] Export failed" ex
                    CaptureCanvasEvents.TriggerExportCompleted(Failed)
                    this.Dispatch(ExportCompleted false)
                    exportInProgress <- false
            }
            Async.StartImmediate(runExport)
        | _ ->
            FShotLog.write "[CaptureCanvas] Cannot export: missing capture result, overlay state, or toplevel"

    /// Ghim vùng chọn thành cửa sổ PinWindow nổi.
    /// Render composite bitmap (crop + annotations), tạo PinWindow tại đúng vị trí
    /// vùng chọn trên màn hình, hiển thị rồi đóng overlay.
    /// Xem 11_07_PinWindow.md, mục 4.
    member private this.ExecutePin() =
        match captureResult, overlayState with
        | Some result, Some state ->
            try
                let selection = state.Selection
                let bounds = selection.Bounds
                FShotLog.write (sprintf "[CaptureCanvas] Pinning selection: %A" bounds)

                // Composite ảnh: crop screenshot + render toàn bộ annotations đã commit.
                let exportBitmap = SceneComposer.renderExport result selection (committedAnnotations state)

                // Kích thước hiển thị (logical DIP) khớp vùng chọn trên màn hình.
                let localBounds = this.ToControlRect bounds
                let logicalW = max 1.0 localBounds.Width
                let logicalH = max 1.0 localBounds.Height

                // macOS: VirtualBounds.TopLeft + localDip.
                let position =
                    CaptureCanvasCoords.pinPosition
                        result.VirtualBounds
                        result.ScaleFactor.Value
                        (OperatingSystem.IsMacOS())
                        { X = localBounds.X; Y = localBounds.Y }

                Dispatcher.UIThread.Post(fun () ->
                    try
                        let pin = PinWindow()
                        pin.Initialize(exportBitmap, position, Size(logicalW, logicalH))
                        pin.Show()
                        pin.Focus() |> ignore
                        FShotLog.write (sprintf "[CaptureCanvas] PinWindow shown at %A size=%.0fx%.0f" position logicalW logicalH)
                        // Đóng overlay chụp để giải phóng toàn màn hình.
                        this.CloseOverlayWindow()
                    with ex ->
                        FShotLog.writeEx "[CaptureCanvas] Failed to create PinWindow" ex
                        exportBitmap.Dispose()
                )
            with ex ->
                FShotLog.writeEx "[CaptureCanvas] Pin render failed" ex
        | _ ->
            FShotLog.write "[CaptureCanvas] Cannot pin: missing capture result or overlay state"

    /// Gửi event đến OverlayState, cập nhật state và vẽ lại.
    member private this.Dispatch(event: OverlayEvent) =
        match overlayState with
        | Some state ->
            let result = OverlayStateLogic.update event state
            overlayState <- Some result.State
            this.ExecuteCommands result.Commands
            this.InvalidateVisual()
            stateChanged.Trigger()
        | None ->
            FShotLog.write "[CaptureCanvas] OverlayState not set; event ignored"

    /// Vị trí tâm vùng chọn hiện tại (dùng cho chỉ báo kích thước nổi).
    member private this.SelectionCenterPoint() : Avalonia.Point =
        let sel = this.Selection
        let local = this.ToControlPoint sel.Bounds.Center
        Avalonia.Point(local.X, local.Y)

    /// Hiển thị chỉ báo kích thước nổi tạm thời, tự mờ sau 1.2 giây (FR-TB-07).
    member private this.ShowSizeIndicator(text: string, position: Avalonia.Point) =
        sizeIndicatorText <- Some text
        sizeIndicatorPosition <- Some position
        sizeIndicatorGeneration <- sizeIndicatorGeneration + 1
        let gen = sizeIndicatorGeneration
        this.InvalidateVisual()
        let run =
            async {
                do! Async.Sleep 1200
                // Marshal về UI thread để tránh race và InvalidateVisual off-thread.
                Dispatcher.UIThread.Post(fun () ->
                    if sizeIndicatorGeneration = gen then
                        sizeIndicatorText <- None
                        sizeIndicatorPosition <- None
                        this.InvalidateVisual()
                )
            }
        Async.Start run

    /// Xử lý một chữ số nhập vào bộ đệm kích thước (FR-ANN-13).
    member private this.HandleNumericInput(digit: char) =
        numericBuffer <- numericBuffer + string digit
        numericBufferGeneration <- numericBufferGeneration + 1
        let gen = numericBufferGeneration
        let pos = this.SelectionCenterPoint()
        this.ShowSizeIndicator(numericBuffer + " px", pos)
        let run =
            async {
                do! Async.Sleep 800
                // Sau khi sleep, async chạy trên thread pool; phải marshal về UI thread
                // trước khi đụng vào state/buffer và gọi InvalidateVisual (tránh crash Avalonia).
                Dispatcher.UIThread.Post(fun () ->
                    if numericBufferGeneration = gen then
                        let buffer = numericBuffer
                        numericBuffer <- ""
                        match System.Int32.TryParse buffer with
                        | true, value ->
                            let size = float value
                            this.Dispatch(SetToolSize size)
                            this.ShowSizeIndicator(sprintf "%.0f px" size, pos)
                        | _ -> ()
                )
            }
        Async.Start run

    /// Hiển thị TextBox tạm tại vị trí (virtual screen space) để nhập text.
    member private this.ShowTextInput(position: FShot.Core.Geometry.Point) =
        this.HideTextInput()
        // Đang gõ chữ: không hiện tooltip đè lên vùng gõ IME.
        tooltipCandidate <- None
        this.HideTooltip()

        let tb = new TextBox()
        tb.AcceptsReturn <- true
        tb.AcceptsTab <- false
        tb.Text <- ""

        let fontSize =
            overlayState
            |> Option.map (fun s -> s.CurrentStyle.FontSize)
            |> Option.defaultValue 14.0

        tb.FontSize <- fontSize

        let color =
            overlayState
            |> Option.map (fun s -> s.CurrentStyle.Color)
            |> Option.defaultValue FShot.Core.Geometry.Color.Red

        let mediaColor = Avalonia.Media.Color.FromArgb(color.A, color.R, color.G, color.B)
        tb.Foreground <- new SolidColorBrush(mediaColor)
        tb.CaretBrush <- new SolidColorBrush(mediaColor)
        tb.Background <- new SolidColorBrush(Avalonia.Media.Color.FromArgb(180uy, 25uy, 25uy, 35uy))
        tb.BorderBrush <- new SolidColorBrush(mediaColor)
        tb.BorderThickness <- Avalonia.Thickness(1.5)
        tb.CornerRadius <- Avalonia.CornerRadius(4.0)
        tb.Padding <- Avalonia.Thickness(6.0, 4.0)
        tb.MinWidth <- 120.0
        tb.MinHeight <- 28.0
        tb.IsVisible <- true
        tb.IsHitTestVisible <- true
        tb.Focusable <- true

        let localPos = this.ToControlPoint position
        Canvas.SetLeft(tb, localPos.X)
        Canvas.SetTop(tb, localPos.Y)

        let isImeInitial = InputMethod.GetIsInputMethodEnabled(tb)
        FShotLog.write (sprintf "[Layer:TextBox] Created TextBox at (%.1f, %.1f) | InputMethodEnabled=%b" localPos.X localPos.Y isImeInitial)

        tb.GotFocus.Add(fun _ ->
            let isIme = InputMethod.GetIsInputMethodEnabled(tb)
            FShotLog.write (sprintf "[Layer:TextBox] GotFocus | IsFocused=%b | InputMethodEnabled=%b" tb.IsFocused isIme)
        )

        tb.LostFocus.Add(fun _ ->
            FShotLog.write (sprintf "[Layer:TextBox] LostFocus | IsFocused=%b | Text=\"%s\"" tb.IsFocused tb.Text)
            this.CommitOrCancelTextInput()
        )

        tb.KeyDown.Add(fun e ->
            FShotLog.write (sprintf "[Layer:TextBox] KeyDown: Key=%A | KeySymbol=%A | Modifiers=%A" e.Key e.KeySymbol e.KeyModifiers)
            let ctrl = e.KeyModifiers.HasFlag(KeyModifiers.Control)
            match e.Key with
            | Key.Enter
            | Key.Return when ctrl ->
                // FR-ANN-21: Ctrl+Enter kết thúc nhập và commit ngay lập tức.
                // Enter thường (không Ctrl) để TextBox tự xuống dòng (AcceptsReturn = true).
                e.Handled <- true
                this.CommitOrCancelTextInput()
            | Key.Escape ->
                e.Handled <- true
                this.HideTextInput()
                this.Dispatch(Cancel)
            | _ -> ()
        )

        tb.KeyUp.Add(fun e ->
            FShotLog.write (sprintf "[Layer:TextBox] KeyUp: Key=%A | KeySymbol=%A" e.Key e.KeySymbol)
        )

        tb.TextInput.Add(fun e ->
            FShotLog.write (sprintf "[Layer:TextBox] TextInput: Text=\"%s\"" e.Text)
        )

        tb.TextChanged.Add(fun _ ->
            FShotLog.write (sprintf "[Layer:TextBox] TextChanged: CurrentText=\"%s\"" tb.Text)
        )

        match this.Parent with
        | :? Canvas as canvas ->
            canvas.Children.Add(tb) |> ignore
            textBox <- Some tb
            let syncFocus = tb.Focus()
            FShotLog.write (sprintf "[Layer:Canvas] tb added to Canvas | Sync Focus()=%b" syncFocus)
            Dispatcher.UIThread.Post(fun () ->
                let asyncFocus = tb.Focus()
                let topLevel = Avalonia.Controls.TopLevel.GetTopLevel(this)
                let focusedEl =
                    if isNull topLevel || isNull topLevel.FocusManager || isNull (topLevel.FocusManager.GetFocusedElement()) then "null"
                    else (topLevel.FocusManager.GetFocusedElement()).GetType().Name
                FShotLog.write (sprintf "[Layer:Canvas] Async tb.Focus()=%b | tb.IsFocused=%b | TopLevel.Focused=%s" asyncFocus tb.IsFocused focusedEl)
            )
        | _ ->
            FShotLog.write "[CaptureCanvas] ShowTextInput: Parent is not Canvas, searching TopLevel"
            let topLevel = Avalonia.Controls.TopLevel.GetTopLevel(this)
            match topLevel with
            | :? Window as window ->
                match window.Content with
                | :? Canvas as canvas ->
                    canvas.Children.Add(tb) |> ignore
                    textBox <- Some tb
                    Dispatcher.UIThread.Post(fun () ->
                        tb.Focus() |> ignore
                    )
                    FShotLog.write "[CaptureCanvas] Avalonia TextBox added to Window Canvas"
                | _ ->
                    FShotLog.write "[CaptureCanvas] Window.Content is not Canvas"
            | _ ->
                FShotLog.write "[CaptureCanvas] Cannot find TopLevel Window"

    /// Ẩn và xóa TextBox tạm.
    member private this.HideTextInput() =
        match textBox with
        | Some tb ->
            textBox <- None
            try
                match tb.Parent with
                | :? Panel as panel ->
                    panel.Children.Remove(tb) |> ignore
                | _ -> ()
            with ex ->
                FShotLog.writeEx "HideTextInput failed" ex
        | None -> ()

    /// Đóng và chốt nội dung text box (commit nếu có chữ, cancel nếu rỗng).
    member private this.CommitOrCancelTextInput() =
        match textBox with
        | Some tb ->
            let text = tb.Text
            this.HideTextInput()
            if String.IsNullOrWhiteSpace text then
                this.Dispatch(Cancel)
            else
                this.Dispatch(TextCommitted text)
        | None -> ()

    override this.OnAttachedToVisualTree(e: Avalonia.VisualTreeAttachmentEventArgs) =
        base.OnAttachedToVisualTree(e)
        FShotLog.write "[CaptureCanvas] Attached to visual tree"
        this.Focus() |> ignore

    override this.OnPointerPressed(e: PointerPressedEventArgs) =
        base.OnPointerPressed(e)
        // Nhấn chuột: ẩn tooltip, không hiện lại cho tới khi sang nút khác (11_11, mục 6.3).
        this.HideTooltip()

        let avPoint = e.GetPosition(this)
        let point = this.ToVirtualPoint(e)

        // Double-click copy (FR-OUT-06, FR-CFG-014): khi bật CopyOnDoubleClick và nhấp đúp chuột trái
        // bên trong vùng chọn, kích hoạt CopyToClipboard ngay.
        let isDoubleClickCopy =
            e.ClickCount = 2
            && e.GetCurrentPoint(this).Properties.IsLeftButtonPressed
            && (match overlayState with
                | Some s -> s.Config.CopyOnDoubleClick
                | None -> false)
            && (this.Selection.Contains point)

        if isDoubleClickCopy then
            FShotLog.write (sprintf "[CaptureCanvas] Double-click copy at (%.1f, %.1f)" point.X point.Y)
            this.Dispatch(Copy)
        else
            // Ưu tiên kiểm tra click vào toolbar trước.
            let toolbarBounds =
                overlayState
                |> Option.map buildRenderModel
                |> Option.bind (fun rm -> rm.Selection)
                |> Option.map (fun sel ->
                    let localBounds = this.ToControlRect sel.Bounds
                    Toolbar.bounds localBounds this.Bounds.Width this.Bounds.Height)

            match toolbarBounds with
            | Some tb when tb.Contains avPoint ->
                this.CommitOrCancelTextInput()
                // Hiệu ứng nhấn: icon lún nhỏ lại (chỉ nút đang được hover, tức nút đang bật).
                Toolbar.hitIndex tb avPoint
                |> Option.filter (fun i -> hoveredIndex = Some i)
                |> Option.iter (fun i ->
                    pressedIndex <- Some i
                    this.AnimateIcon(i, ToolbarVisuals.pressedScale, ToolbarVisuals.pressDurationMs, Easing.Linear)
                    this.InvalidateVisual())
                match Toolbar.hitTool tb avPoint with
                | Some hit ->
                    match hit with
                    | Toolbar.ToolHit tool ->
                        FShotLog.write (sprintf "[CaptureCanvas] Toolbar click at %A -> SelectTool %A" avPoint tool)
                        this.Dispatch(SelectTool tool)
                    | Toolbar.ActionHit action ->
                        FShotLog.write (sprintf "[CaptureCanvas] Toolbar click at %A -> ToolbarAction %A" avPoint action)
                        this.Dispatch(ToolbarAction action)
                | None ->
                    // Click vào toolbar nhưng không trúng nút; log để debug.
                    FShotLog.write (sprintf "[CaptureCanvas] Toolbar click at %A inside tb=%A but hit no button" avPoint tb)
                    ()
            | _ ->
                if textBox.IsSome then
                    // Click ra ngoài text box: kết thúc nhập text trước, không vẽ đè tool mới ngay
                    this.CommitOrCancelTextInput()
                else
                    // Đảm bảo control có focus để nhận phím tắt.
                    this.Focus() |> ignore

                    FShotLog.write (sprintf "[CaptureCanvas] PointerPressed at (%.1f, %.1f)" point.X point.Y)

                    // Capture pointer để nhận sự kiện moved/released ngay cả khi chuột ra ngoài control.
                    e.Pointer.Capture(this) |> ignore

                    this.Dispatch(PointerPressed(point))

    /// Bảng màu toolbar suy từ UiColor / ContrastUiColor của người dùng (11_11, mục 5.1).
    member private this.ToolbarPalette() : ToolbarPalette =
        let ui, contrast =
            match overlayState with
            | Some s -> s.Config.UiColor, s.Config.ContrastUiColor
            | None -> ConfigSnapshot.Default.UiColor, ConfigSnapshot.Default.ContrastUiColor
        match paletteCache with
        | Some (cachedUi, cachedContrast, palette) when cachedUi = ui && cachedContrast = contrast -> palette
        | _ ->
            let palette = ToolbarVisuals.derivePalette ui contrast
            paletteCache <- Some (ui, contrast, palette)
            palette

    /// Hệ số phóng hiện tại của icon thứ i tại thời điểm now.
    member private this.IconScaleAt(i: int, now: int64) : float =
        match iconAnims[i] with
        | Some (startValue, target, start, durationMs, easing) ->
            ToolbarVisuals.animatedValue startValue target (elapsedMsSince start now) durationMs easing
        | None -> iconScales[i]

    /// Bắt đầu chuyển động phóng icon thứ i tới giá trị đích, tiếp nối từ giá trị hiện tại (không giật).
    member private this.AnimateIcon(i: int, target: float, durationMs: float, easing: Easing) =
        if i >= 0 && i < iconScales.Length then
            let now = Stopwatch.GetTimestamp()
            let current = this.IconScaleAt(i, now)
            if abs (current - target) < 0.001 then
                iconScales[i] <- target
                iconAnims[i] <- None
            else
                iconScales[i] <- current
                iconAnims[i] <- Some (current, target, now, durationMs, easing)
                this.EnsureFrameTimer()

    member private this.EnsureFrameTimer() =
        match frameTimer with
        | Some timer ->
            if not timer.IsEnabled then timer.Start()
        | None ->
            let timer = DispatcherTimer()
            timer.Interval <- TimeSpan.FromMilliseconds 16.0
            timer.Tick.Add(fun _ -> this.OnFrameTick())
            frameTimer <- Some timer
            timer.Start()

    /// Mỗi khung hình: cập nhật hệ số phóng, vẽ lại; không còn chuyển động thì dừng bộ hẹn giờ.
    member private this.OnFrameTick() =
        let now = Stopwatch.GetTimestamp()
        let mutable running = false
        for i in 0 .. iconAnims.Length - 1 do
            match iconAnims[i] with
            | Some (_, target, start, durationMs, _) ->
                if elapsedMsSince start now >= durationMs then
                    iconScales[i] <- target
                    iconAnims[i] <- None
                else
                    iconScales[i] <- this.IconScaleAt(i, now)
                    running <- true
            | None -> ()
        this.InvalidateVisual()
        if not running then
            frameTimer |> Option.iter (fun timer -> timer.Stop())

    /// Đổi nút đang hover: nút cũ thu nhỏ lại, nút mới phóng to.
    member private this.SetHoveredIndex(newHover: int option) =
        if newHover <> hoveredIndex then
            hoveredIndex
            |> Option.iter (fun i ->
                if pressedIndex <> Some i then
                    this.AnimateIcon(i, ToolbarVisuals.restScale, ToolbarVisuals.leaveDurationMs, Easing.EaseInOut))
            newHover
            |> Option.iter (fun i ->
                this.AnimateIcon(i, ToolbarVisuals.hoverScale, ToolbarVisuals.enterDurationMs, Easing.EaseOut))
            hoveredIndex <- newHover
            this.InvalidateVisual()

    /// Cập nhật hover theo vị trí chuột (tọa độ control). Đang kéo thì không hover (11_11, mục 3.3).
    /// Chỉ nút đang bật mới được tô sáng và phóng icon.
    member private this.UpdateHover(avPoint: Avalonia.Point) =
        let target =
            if this.IsDragging() then NotOnToolbar
            else this.ToolbarTargetAt avPoint
        let newHover =
            match target with
            | EnabledButton item -> Toolbar.indexOf item
            | _ -> None
        this.SetHoveredIndex newHover

        // Tooltip hiện cho cả nút tắt (kèm ghi chú), nhưng không hiện khi đang gõ chữ (tránh đè vùng gõ IME).
        let tooltipTarget =
            if textBox.IsSome then None
            else
                match target with
                | EnabledButton item
                | DisabledButton item -> Toolbar.indexOf item
                | _ -> None
        this.UpdateTooltipCandidate tooltipTarget

    /// Ẩn tooltip và huỷ lần hẹn hiện đang chờ. Không hiện lại cho tới khi chuột sang nút khác.
    member private this.HideTooltip() =
        tooltipGeneration <- tooltipGeneration + 1
        if tooltipIndex.IsSome then
            tooltipIndex <- None
            tooltipHiddenAt <- Stopwatch.GetTimestamp()
            this.InvalidateVisual()

    /// Đổi ứng viên tooltip (11_11, mục 6.3): lần đầu chờ 450 ms; đang hiện hoặc vừa ẩn (< 600 ms) thì hiện ngay.
    member private this.UpdateTooltipCandidate(candidate: int option) =
        if candidate <> tooltipCandidate then
            let wasShowing = tooltipIndex.IsSome
            this.HideTooltip()
            tooltipCandidate <- candidate
            match candidate with
            | Some i ->
                let recentlyHidden =
                    tooltipHiddenAt <> 0L
                    && elapsedMsSince tooltipHiddenAt (Stopwatch.GetTimestamp()) <= ToolbarVisuals.tooltipWarmWindowMs
                if wasShowing || recentlyHidden then
                    tooltipIndex <- Some i
                    this.InvalidateVisual()
                else
                    let gen = tooltipGeneration
                    async {
                        do! Async.Sleep ToolbarVisuals.tooltipDelayMs
                        Dispatcher.UIThread.Post(fun () ->
                            if tooltipGeneration = gen
                               && tooltipCandidate = Some i
                               && textBox.IsNone
                               && not (this.IsDragging()) then
                                tooltipIndex <- Some i
                                this.InvalidateVisual())
                    }
                    |> Async.Start
            | None -> ()

    /// Vẽ tooltip "Tên công cụ [phím]" cạnh nút đang hover (11_11, mục 6.1, 6.4, 6.5).
    member private this.RenderTooltip(context: DrawingContext) =
        match tooltipIndex, overlayState with
        | Some i, Some s ->
            match s.Selection.State, Toolbar.itemAt i with
            | SelectionState.Selected, Some item ->
                let localBounds = this.ToControlRect s.Selection.Bounds
                let canvasW = this.Bounds.Width
                let canvasH = this.Bounds.Height
                let placement = Toolbar.choosePlacement localBounds canvasW canvasH
                let tb = Toolbar.bounds localBounds canvasW canvasH
                let button = Toolbar.itemRect tb i

                let palette = this.ToolbarPalette()
                let culture = System.Globalization.CultureInfo.CurrentUICulture
                // Ngôn ngữ hiện hành của toàn app (11_13), không tính lại từ cấu hình mỗi lần vẽ.
                let language = FShot.UI.Localization.Localizer.current ()
                let tr (key: string) = FShot.UI.Localization.UiText.get language key
                let enabled = ToolbarInteraction.isEnabled s.History.CanUndo s.History.CanRedo item
                let textColor = palette.TooltipText
                let withAlpha (a: byte) (c: Avalonia.Media.Color) = Avalonia.Media.Color.FromArgb(a, c.R, c.G, c.B)

                let makeText (text: string) (family: string) (size: float) (weight: Avalonia.Media.FontWeight) (color: Avalonia.Media.Color) =
                    new FormattedText(
                        text,
                        culture,
                        Avalonia.Media.FlowDirection.LeftToRight,
                        new Typeface(Avalonia.Media.FontFamily(family), Avalonia.Media.FontStyle.Normal, weight),
                        size,
                        new SolidColorBrush(color))

                let nameFont = ToolbarVisuals.tooltipFontFamily language
                let nameText = makeText (tr (ToolbarInteraction.textKey item)) nameFont 13.0 Avalonia.Media.FontWeight.Normal textColor
                let keyText =
                    ToolbarInteraction.shortcutLabel item
                    |> Option.map (fun k -> makeText k ToolbarVisuals.keycapFontFamily 11.0 Avalonia.Media.FontWeight.SemiBold (withAlpha 0xE6uy textColor))
                let noteText =
                    if enabled then None
                    else
                        ToolbarInteraction.disabledHintKey item
                        |> Option.map (fun key -> makeText ("· " + tr key) nameFont 11.0 Avalonia.Media.FontWeight.Normal (withAlpha 0x8Cuy textColor))

                let padX, padY, gap = 8.0, 4.0, 8.0
                let keyPadX, keyPadY = 5.0, 1.0
                let keyBoxW = keyText |> Option.map (fun t -> t.Width + keyPadX * 2.0) |> Option.defaultValue 0.0
                let keyBoxH = keyText |> Option.map (fun t -> t.Height + keyPadY * 2.0) |> Option.defaultValue 0.0
                let noteH = noteText |> Option.map (fun t -> t.Height) |> Option.defaultValue 0.0
                let noteW = noteText |> Option.map (fun t -> gap + t.Width) |> Option.defaultValue 0.0
                let width =
                    padX + nameText.Width
                    + (if keyText.IsSome then gap + keyBoxW else 0.0)
                    + noteW + padX
                let height = (List.max [ nameText.Height; keyBoxH; noteH ]) + padY * 2.0

                let origin = Toolbar.tooltipOrigin placement tb button (Avalonia.Size(width, height)) canvasW canvasH
                let rect = Avalonia.Rect(origin.X, origin.Y, width, height)
                let centerY = rect.Y + height / 2.0

                context.FillRectangle(new SolidColorBrush(palette.TooltipBackground), rect, 6.0f)
                let afterName = rect.X + padX + nameText.Width
                context.DrawText(nameText, Avalonia.Point(rect.X + padX, centerY - nameText.Height / 2.0))

                let afterKey =
                    match keyText with
                    | Some t ->
                        let boxX = afterName + gap
                        let box = Avalonia.Rect(boxX, centerY - keyBoxH / 2.0, keyBoxW, keyBoxH)
                        context.FillRectangle(new SolidColorBrush(withAlpha 0x1Fuy textColor), box, 4.0f)
                        let inner = Avalonia.Rect(box.X + 0.5, box.Y + 0.5, box.Width - 1.0, box.Height - 1.0)
                        context.DrawRectangle(null, new Pen(new SolidColorBrush(withAlpha 0x59uy textColor), 1.0), inner, 4.0, 4.0)
                        context.DrawText(t, Avalonia.Point(boxX + keyPadX, centerY - t.Height / 2.0))
                        boxX + keyBoxW
                    | None -> afterName

                match noteText with
                | Some t -> context.DrawText(t, Avalonia.Point(afterKey + gap, centerY - t.Height / 2.0))
                | None -> ()
            | _ -> ()
        | _ -> ()

    /// Bỏ trạng thái nhấn: icon về kích thước hover (nếu chuột còn trên nút) hoặc kích thước thường.
    member private this.ReleasePressedButton() =
        match pressedIndex with
        | Some i ->
            pressedIndex <- None
            let target = if hoveredIndex = Some i then ToolbarVisuals.hoverScale else ToolbarVisuals.restScale
            this.AnimateIcon(i, target, ToolbarVisuals.releaseDurationMs, Easing.EaseOut)
            this.InvalidateVisual()
        | None -> ()

    /// Đang kéo: quét/di chuyển/co giãn vùng chọn, vẽ hoặc kéo chú thích.
    /// Khi đang kéo, chuột đi ngang toolbar không được tính là hover (11_11, mục 3.3).
    member private this.IsDragging() : bool =
        match overlayState with
        | None -> false
        | Some s ->
            let selectionDragging =
                match s.Selection.State with
                | SelectionState.Selecting
                | SelectionState.Moving
                | SelectionState.Resizing _ -> true
                | _ -> false
            let annotationDragging =
                match s.AnnotationInteraction with
                | DrawingPreview _
                | FreehandDrawing _
                | MovingAnnotation _ -> true
                | _ -> false
            selectionDragging || annotationDragging

    /// Xác định chuột (tọa độ control) đang ở đâu so với toolbar.
    /// Dùng cùng hàm Toolbar.bounds / Toolbar.hitTool với phần xử lý click để hover và click không lệch nhau.
    member private this.ToolbarTargetAt(avPoint: Avalonia.Point) : ToolbarPointerTarget =
        match overlayState with
        | None -> NotOnToolbar
        | Some s ->
            match s.Selection.State with
            | SelectionState.Selected
            | SelectionState.Moving
            | SelectionState.Resizing _ ->
                let localBounds = this.ToControlRect s.Selection.Bounds
                let tb = Toolbar.bounds localBounds this.Bounds.Width this.Bounds.Height
                if not (tb.Contains avPoint) then
                    NotOnToolbar
                else
                    let itemOpt =
                        match Toolbar.hitTool tb avPoint with
                        | Some (Toolbar.ToolHit tool) -> Some (ToolItem tool)
                        | Some (Toolbar.ActionHit action) -> Some (ActionItem action)
                        | None -> None
                    match itemOpt with
                    | None -> ToolbarBackground
                    | Some item ->
                        if ToolbarInteraction.isEnabled s.History.CanUndo s.History.CanRedo item then
                            EnabledButton item
                        else
                            DisabledButton item
            | _ -> NotOnToolbar

    /// Tính và gán con trỏ chuột. Chỉ gán lại khi loại con trỏ thay đổi.
    /// point: tọa độ Virtual Screen; avPoint: tọa độ control.
    member private this.UpdateCursor(point: FShot.Core.Geometry.Point, avPoint: Avalonia.Point) =
        let sel = this.Selection
        let isInside =
            point.X >= sel.Bounds.Left && point.X <= sel.Bounds.Right
            && point.Y >= sel.Bounds.Top && point.Y <= sel.Bounds.Bottom

        let isSelectionTool =
            match overlayState with
            | Some s -> s.CurrentTool = SelectionTool
            | None -> true

        let input : CursorInput = {
            SelectionState = sel.State
            IsSelectionTool = isSelectionTool
            HandleUnderPointer = sel.HitTestHandle point
            IsInsideSelection = isInside
            IsDragging = this.IsDragging()
            Toolbar = this.ToolbarTargetAt avPoint
        }

        let kind = ToolbarInteraction.decideCursor input
        if kind <> currentCursorKind then
            currentCursorKind <- kind
            this.Cursor <- cursorFor kind

    override this.OnPointerMoved(e: PointerEventArgs) =
        base.OnPointerMoved(e)
        let point = this.ToVirtualPoint(e)

        this.Dispatch(PointerMoved(point))

        // Cập nhật con trỏ chuột và hover theo vị trí (gồm cả toolbar), xem 11_11 mục 3 và 4.
        let avPoint = e.GetPosition(this)
        this.UpdateCursor(point, avPoint)
        this.UpdateHover(avPoint)

        let sel = this.Selection
        // Giảm log spam: chỉ log moved khi vùng chọn thay đổi đáng kể.
        if sel.State <> SelectionState.Idle then
            if int sel.Bounds.Width % 20 = 0 || int sel.Bounds.Height % 20 = 0 then
                FShotLog.write (sprintf "[CaptureCanvas] PointerMoved -> bounds: %A" sel.Bounds)

    override this.OnPointerExited(e: PointerEventArgs) =
        base.OnPointerExited(e)
        // Chuột rời canvas: bỏ nhấn, bỏ hover (11_11, mục 7.4).
        pressedIndex
        |> Option.iter (fun i -> this.AnimateIcon(i, ToolbarVisuals.restScale, ToolbarVisuals.leaveDurationMs, Easing.EaseInOut))
        pressedIndex <- None
        this.SetHoveredIndex None
        this.UpdateTooltipCandidate None

    override this.OnPointerReleased(e: PointerReleasedEventArgs) =
        base.OnPointerReleased(e)
        FShotLog.write "[CaptureCanvas] PointerReleased"

        // Release pointer capture.
        e.Pointer.Capture(null) |> ignore

        this.Dispatch(PointerReleased)

        let sel = this.Selection
        let point = this.ToVirtualPoint(e)

        // Dùng chung hàm quyết định con trỏ với PointerMoved: thả chuột trên nút toolbar vẫn giữ bàn tay.
        let avPoint = e.GetPosition(this)
        this.UpdateCursor(point, avPoint)
        this.UpdateHover(avPoint)
        this.ReleasePressedButton()

        match sel.State with
        | Selecting ->
            FShotLog.write (sprintf "[CaptureCanvas] Vùng chọn hoàn tất: %A" sel.Bounds)
        | Moving
        | Resizing _ ->
            FShotLog.write (sprintf "[CaptureCanvas] Tương tác hoàn tất: %A" sel.Bounds)
        | _ -> ()

    override this.OnTextInput(e: TextInputEventArgs) =
        base.OnTextInput(e)
        FShotLog.write (sprintf "[Layer:Canvas] TextInput: Text=\"%s\" | textBox.IsSome=%b" e.Text textBox.IsSome)

    override this.OnKeyDown(e: KeyEventArgs) =
        base.OnKeyDown(e)
        this.HideTooltip()
        let keyString = this.ToKeyString(e)
        let isFocused = this.IsFocused
        FShotLog.write (sprintf "[Layer:Canvas] KeyDown: %s | Key: %A | Canvas.IsFocused: %b | textBox.IsSome: %b" keyString e.Key isFocused textBox.IsSome)

        // Khi đang nhập text (TextBox đang hiển thị), không chặn phím: để TextBox và IME xử lý.
        // Ngoại lệ: Escape thì đóng/hủy text input.
        if e.Key = Key.Escape && textBox.IsSome then
            this.CommitOrCancelTextInput()
        elif textBox.IsSome then
            ()
        else
            // Phím tắt của toolbar đọc từ bảng gán phím dùng chung với tooltip (11_12, mục 1).
            // Dùng e.Key (phím vật lý) thay vì chuỗi IME để tránh bị bộ gõ tiếng Việt bắt mất.
            let ctrlPressed = e.KeyModifiers.HasFlag(KeyModifiers.Control)
            let shiftPressed = e.KeyModifiers.HasFlag(KeyModifiers.Shift)
            let toolbarEvent =
                ToolbarInteraction.tryMatch e.Key ctrlPressed shiftPressed
                |> Option.bind ToolbarInteraction.toOverlayEvent
            match toolbarEvent with
            | Some overlayEvent -> this.Dispatch(overlayEvent)
            | None -> this.HandleNonToolbarKey(e, keyString, ctrlPressed)

    /// Phím không thuộc toolbar: chọn tất cả, mở bằng app ngoài, z-order, modifier, xoá, phím số.
    member private this.HandleNonToolbarKey(e: KeyEventArgs, keyString: string, ctrlPressed: bool) =
        match e.Key with
        // Phím không thuộc toolbar.
        | Key.A when ctrlPressed ->
            this.Dispatch(SelectAll)
        | Key.O when ctrlPressed ->
            this.Dispatch(OpenWithExternalApp)
        // Z-order của chú thích đang chọn (FR-UNDO-006).
        | Key.PageUp -> this.Dispatch(BringForward)
        | Key.PageDown -> this.Dispatch(SendBackward)
        | Key.Home -> this.Dispatch(BringToFront)
        | Key.End -> this.Dispatch(SendToBack)
        // Ctrl modifier được gửi riêng để state machine biết khi nào đang khóa tỉ lệ.
        // Sử dụng e.Key thay vì modifier string để tránh IME nuốt mất sự kiện Ctrl khi đang gõ tiếng Việt.
        | Key.LeftCtrl
        | Key.RightCtrl -> this.Dispatch(CtrlModifier true)
        // Shift modifier cho mirror-resize (FR-SEL-16).
        | Key.LeftShift
        | Key.RightShift -> this.Dispatch(ShiftModifier true)
        // Xóa chú thích đang chọn bằng Delete/Backspace (FR-ANN-20).
        // Backspace giữ Ctrl được giữ nguyên để đi qua KeyDown → isCancelKey (Ctrl+Backspace hủy).
        | Key.Delete -> this.Dispatch(DeleteSelectedAnnotation)
        | Key.Back when not (e.KeyModifiers.HasFlag(KeyModifiers.Control)) ->
            this.Dispatch(DeleteSelectedAnnotation)
        | Key.D0 | Key.D1 | Key.D2 | Key.D3 | Key.D4 | Key.D5 | Key.D6 | Key.D7 | Key.D8 | Key.D9
        | Key.NumPad0 | Key.NumPad1 | Key.NumPad2 | Key.NumPad3 | Key.NumPad4
        | Key.NumPad5 | Key.NumPad6 | Key.NumPad7 | Key.NumPad8 | Key.NumPad9 ->
            if e.KeyModifiers.HasFlag(KeyModifiers.Control) || e.KeyModifiers.HasFlag(KeyModifiers.Alt) then
                this.Dispatch(KeyDown(keyString))
            else
                let digit =
                    match e.Key with
                    | Key.D0 | Key.NumPad0 -> '0'
                    | Key.D1 | Key.NumPad1 -> '1'
                    | Key.D2 | Key.NumPad2 -> '2'
                    | Key.D3 | Key.NumPad3 -> '3'
                    | Key.D4 | Key.NumPad4 -> '4'
                    | Key.D5 | Key.NumPad5 -> '5'
                    | Key.D6 | Key.NumPad6 -> '6'
                    | Key.D7 | Key.NumPad7 -> '7'
                    | Key.D8 | Key.NumPad8 -> '8'
                    | _ -> '9'
                this.HandleNumericInput(digit)
        | _ -> this.Dispatch(KeyDown(keyString))

    override this.OnKeyUp(e: KeyEventArgs) =
        base.OnKeyUp(e)
        // Reset modifier; các phím tắt tool đã xử lý ở OnKeyDown.
        match e.Key with
        | Key.LeftCtrl
        | Key.RightCtrl -> this.Dispatch(CtrlModifier false)
        | Key.LeftShift
        | Key.RightShift -> this.Dispatch(ShiftModifier false)
        | _ -> ()

    override this.OnPointerWheelChanged(e: PointerWheelEventArgs) =
        base.OnPointerWheelChanged(e)
        this.HideTooltip()
        let deltaY = e.Delta.Y
        // Bỏ qua khi giữ Ctrl (Ctrl + wheel dùng cho thu phóng vùng chọn ở tương lai).
        if deltaY <> 0.0 && not (e.KeyModifiers.HasFlag(KeyModifiers.Control)) then
            let currentSize =
                match overlayState with
                | Some s ->
                    match s.CurrentTool with
                    | TextTool -> s.CurrentStyle.FontSize
                    | _ -> s.CurrentStyle.StrokeWidth.Value
                | None -> 2.0

            // Bước nhảy thích ứng: < 10px thay đổi ±1, >= 10px thay đổi ±2 (FR-ANN-14).
            let step = if currentSize < 10.0 then 1.0 else 2.0
            let delta = if deltaY > 0.0 then step else -step
            this.Dispatch(AdjustToolSize delta)

            // Hiển thị chỉ báo kích thước mới.
            match overlayState with
            | Some s ->
                let size =
                    match s.CurrentTool with
                    | TextTool -> s.CurrentStyle.FontSize
                    | _ -> s.CurrentStyle.StrokeWidth.Value
                let pos = this.SelectionCenterPoint()
                this.ShowSizeIndicator(sprintf "%.0f px" size, pos)
            | None -> ()

    /// Tạo WriteableBitmap từ CaptureResult.
    member private this.CreateBitmap(result: CaptureResult) : WriteableBitmap =
        let bitmap = new WriteableBitmap(
            PixelSize(result.Width, result.Height),
            Avalonia.Vector(96.0, 96.0),
            Avalonia.Platform.PixelFormat.Bgra8888,
            Avalonia.Platform.AlphaFormat.Premul
        )

        use framebuffer = bitmap.Lock()
        let ptr = framebuffer.Address
        System.Runtime.InteropServices.Marshal.Copy(
            result.Pixels,
            0,
            ptr,
            result.TotalBytes
        )

        bitmap

    /// Cập nhật FPS counter và đo thời gian render.
    /// Lưu ý: FPS chỉ có ý nghĩa khi có tương tác liên tục; khi idle, Avalonia không render.
    member private this.UpdateFps(frameTimeMs: float) =
        frameCount <- frameCount + 1
        let now = Stopwatch.GetTimestamp()
        let elapsedSeconds = float (now - lastFpsUpdate) / float Stopwatch.Frequency

        // Cập nhật trung bình động thời gian render frame.
        if averageFrameTimeMs = 0.0 then
            averageFrameTimeMs <- frameTimeMs
        else
            averageFrameTimeMs <- averageFrameTimeMs * 0.9 + frameTimeMs * 0.1

        lastFrameTimeMs <- frameTimeMs

        if elapsedSeconds >= 1.0 then
            currentFps <- float frameCount / elapsedSeconds
            frameCount <- 0
            lastFpsUpdate <- now

            // Đánh giá hiệu năng dựa trên AvgFrameTime thay vì FPS khi idle.
            let fpsNote =
                if averageFrameTimeMs <= 16.67 then "[PASS]"
                elif averageFrameTimeMs <= 33.33 then "[OK]"
                else "[SLOW]"

            FShotLog.write(
                sprintf "[CaptureCanvas] FPS: %.1f | FrameTime: %.2f ms | AvgFrameTime: %.2f ms %s"
                    currentFps
                    lastFrameTimeMs
                    averageFrameTimeMs
                    fpsNote
            )

    /// Vẽ dimming layer ngoài vùng chọn.
    /// Flameshot-style: nền tối trung tính #000000 với alpha ~70% (180/255).
    /// Trước khi chọn vùng: toàn màn hình được phủ mờ tối êm dịu, không gắt mắt.
    /// Sau khi chọn vùng: 4 strips ngoài vùng chọn được phủ mờ tối; capture region trong suốt sáng rõ.
    /// Xem 11_09_OverlayStateIntegration.md, mục 5.2.
    member private this.RenderDimming(context: DrawingContext, selectionOption: Selection option) =
        let fullBounds = this.Bounds

        // Độ mờ lớp phủ ngoài vùng chọn: đọc từ Config.ContrastOpacity (0–255).
        // Mặc định 190 (~74%).
        let opacity =
            overlayState
            |> Option.map (fun s -> s.Config.ContrastOpacity)
            |> Option.defaultValue 190uy

        let dimColor = overlayState |> Option.map (fun s -> s.Config.ContrastUiColor) |> Option.defaultValue { R = 0uy; G = 0uy; B = 0uy; A = 255uy }
        let outerBrush = new SolidColorBrush(Avalonia.Media.Color.FromArgb(opacity, dimColor.R, dimColor.G, dimColor.B))

        match selectionOption with
        | Some selection when selection.State <> SelectionState.Idle ->
            match captureResult with
            | Some _ ->
                let localBounds = this.ToControlRect selection.Bounds
                let selectionRect =
                    Avalonia.Rect(
                        localBounds.X,
                        localBounds.Y,
                        localBounds.Width,
                        localBounds.Height
                    )

                // Vẽ 4 strips đen mờ xung quanh vùng chọn.
                context.FillRectangle(outerBrush, Avalonia.Rect(0.0, 0.0, fullBounds.Width, selectionRect.Y))
                context.FillRectangle(outerBrush, Avalonia.Rect(0.0, selectionRect.Bottom, fullBounds.Width, fullBounds.Height - selectionRect.Bottom))
                context.FillRectangle(outerBrush, Avalonia.Rect(0.0, selectionRect.Y, selectionRect.X, selectionRect.Height))
                context.FillRectangle(outerBrush, Avalonia.Rect(selectionRect.Right, selectionRect.Y, fullBounds.Width - selectionRect.Right, selectionRect.Height))
            | None -> ()
        | _ ->
            // Chưa có vùng chọn: dimming tối toàn màn hình.
            context.FillRectangle(outerBrush, fullBounds)

    /// Vẽ toolbar đơn giản quanh vùng chọn.
    member private this.RenderToolbar(context: DrawingContext, renderModel: RenderModel) =
        if not renderModel.ToolbarVisible then
            ()
        else
            match renderModel.Selection with
            | None -> ()
            | Some selection ->
                let localBounds = this.ToControlRect selection.Bounds
                let tb = Toolbar.bounds localBounds this.Bounds.Width this.Bounds.Height
                Toolbar.draw
                    context
                    tb
                    (this.ToolbarPalette())
                    renderModel.CurrentTool
                    renderModel.CanUndo
                    renderModel.CanRedo
                    hoveredIndex
                    pressedIndex
                    (fun i -> iconScales[i])

    /// Vẽ vùng chọn và các handle lên overlay theo thiết kế Single Thin Border + Outward Pins.
    /// Xem 03_08_SelectionBorderAndHandles.md.
    member private this.RenderSelectionOverlay(context: DrawingContext, selection: Selection) =
        match captureResult with
        | Some result ->
            let localBounds = this.ToControlRect selection.Bounds
            let selectionRect =
                Avalonia.Rect(
                    localBounds.X,
                    localBounds.Y,
                    localBounds.Width,
                    localBounds.Height
                )

            // Capture region hiển thị desktop gốc rõ; bắt buộc fill brush trong suốt (alpha 0)
            // để Avalonia HitTest nhận diện vùng chọn và bắt trọn các sự kiện chuột khi vẽ annotation.
            let innerBrush = new SolidColorBrush(Avalonia.Media.Color.FromArgb(0uy, 0uy, 150uy, 255uy))
            context.FillRectangle(innerBrush, selectionRect)

            // Màu accent chính (uiColor), mặc định pastel #5FA8D3.
            let uiColor =
                overlayState
                |> Option.map (fun s -> s.Config.UiColor)
                |> Option.defaultValue { R = 95uy; G = 168uy; B = 211uy; A = 255uy }

            let toAv (c: FShot.Core.Geometry.Color) =
                Avalonia.Media.Color.FromArgb(c.A, c.R, c.G, c.B)

            let borderColor = toAv uiColor
            let borderBrush = new SolidColorBrush(borderColor)

            // Đường viền đơn mảnh căn nửa pixel ra ngoài biên (BorderRect = Inflate(0.5)).
            let borderRect = selectionRect.Inflate(0.5)

            // Kích thước viewport control-local (để kẹp biên pin khi vùng chọn chạm sát mép).
            let screenW = if this.Bounds.Width > 0.0 then this.Bounds.Width else result.VirtualBounds.Width
            let screenH = if this.Bounds.Height > 0.0 then this.Bounds.Height else result.VirtualBounds.Height
            let pinRadius = Selection.HandleRadius

            let clampVal (v: float) (minV: float) (maxV: float) =
                if v < minV then minV
                elif v > maxV then maxV
                else v

            match selection.State with
            | SelectionState.Selecting ->
                // Giai đoạn quét chuột (AoE IV Marquee): tô sáng nhẹ 2% + khung dây đơn mảnh + 4 góc chữ L.
                let tintBrush = new SolidColorBrush(Avalonia.Media.Color.FromArgb(0x06uy, 0xFFuy, 0xFFuy, 0xFFuy))
                context.FillRectangle(tintBrush, selectionRect)

                let wirePen = new Pen(borderBrush, 1.2)
                context.DrawRectangle(null, wirePen, borderRect)

                let bracketPen = new Pen(Brushes.White, 2.0, lineCap = PenLineCap.Round)
                let l = 6.0
                let x = selectionRect.X
                let y = selectionRect.Y
                let rgt = selectionRect.Right
                let btm = selectionRect.Bottom
                // 4 dấu ngoặc chữ L ôm sát mép ngoài 4 góc.
                context.DrawLine(bracketPen, Avalonia.Point(x, y), Avalonia.Point(x - l, y))
                context.DrawLine(bracketPen, Avalonia.Point(x, y), Avalonia.Point(x, y - l))
                context.DrawLine(bracketPen, Avalonia.Point(rgt, y), Avalonia.Point(rgt + l, y))
                context.DrawLine(bracketPen, Avalonia.Point(rgt, y), Avalonia.Point(rgt, y - l))
                context.DrawLine(bracketPen, Avalonia.Point(x, btm), Avalonia.Point(x - l, btm))
                context.DrawLine(bracketPen, Avalonia.Point(x, btm), Avalonia.Point(x, btm + l))
                context.DrawLine(bracketPen, Avalonia.Point(rgt, btm), Avalonia.Point(rgt + l, btm))
                context.DrawLine(bracketPen, Avalonia.Point(rgt, btm), Avalonia.Point(rgt, btm + l))

            | SelectionState.Selected
            | SelectionState.Moving
            | SelectionState.Resizing _ ->
                // Đường viền đơn mảnh 1.5px.
                let outerPen = new Pen(borderBrush, 1.5)
                context.DrawRectangle(null, outerPen, borderRect)

                // 8 điểm Pin tròn phẳng lệch ngoài (Flameshot slim pin).
                let pinFill = new SolidColorBrush(borderColor)
                let pinPen = new Pen(Brushes.White, 1.0)

                // Ngưỡng ẩn pin cạnh khi vùng chọn quá nhỏ (mục 3.4).
                let minW = 32.0
                let minH = 32.0

                for (handle, center) in selection.HandleCenters do
                    let visible =
                        match handle with
                        | Top
                        | Bottom -> selection.Bounds.Width >= minW
                        | Left
                        | Right -> selection.Bounds.Height >= minH
                        | _ -> true

                    if visible then
                        let localCenter = this.ToControlPoint center
                        let cx = localCenter.X
                        let cy = localCenter.Y
                        let cxClamped = clampVal cx pinRadius (screenW - pinRadius)
                        let cyClamped = clampVal cy pinRadius (screenH - pinRadius)
                        context.DrawEllipse(pinFill, pinPen, Avalonia.Point(cxClamped, cyClamped), pinRadius, pinRadius)

            | SelectionState.Idle -> ()
        | None -> ()

    /// Vẽ huy hiệu thông tin hình học vùng chọn `W × H + X + Y` (FR-SEL-12).
    member private this.RenderGeometryBadge(context: DrawingContext, renderModel: RenderModel) =
        match renderModel.Selection, renderModel.GeometryText with
        | Some selection, Some text ->
            match captureResult with
            | Some _ ->
                let localBounds = this.ToControlRect selection.Bounds
                let selRect =
                    Avalonia.Rect(
                        localBounds.X,
                        localBounds.Y,
                        localBounds.Width,
                        localBounds.Height
                    )

                let badgeText =
                    new FormattedText(
                        text,
                        System.Globalization.CultureInfo.CurrentCulture,
                        FlowDirection.LeftToRight,
                        new Typeface(FontFamily.Default, FontStyle.Normal, FontWeight.SemiBold),
                        13.0,
                        new SolidColorBrush(Avalonia.Media.Color.FromArgb(0xFFuy, 0xFFuy, 0xFFuy, 0xFFuy))
                    )
                let paddingX = 8.0
                let paddingY = 4.0
                let badgeW = badgeText.Width + paddingX * 2.0
                let badgeH = badgeText.Height + paddingY * 2.0

                // Mặc định nổi trên cạnh trên, cách mép 8px; lật xuống dưới nếu sát mép trên màn hình.
                let aboveY = selRect.Y - badgeH - 8.0
                let badgeY = if aboveY < 0.0 then selRect.Bottom + 8.0 else aboveY
                let badgeX = selRect.X + 8.0

                let badgeRect = Avalonia.Rect(badgeX, badgeY, badgeW, badgeH)
                let bgBrush = new SolidColorBrush(Avalonia.Media.Color.FromArgb(0xCCuy, 0x1Euy, 0x29uy, 0x3Buy))
                context.FillRectangle(bgBrush, badgeRect, 6.0f)
                context.DrawText(badgeText, Avalonia.Point(badgeRect.X + paddingX, badgeRect.Y + paddingY))
            | None -> ()
        | _ -> ()

    /// Vẽ khung chọn + 4 handle góc cho chú thích đang được chọn (FR-ANN-18).
    /// Khung đứt nét Kawaii Blue #38BDF8 bao quanh bounding box, handle nền trắng viền xanh.
    member private this.RenderSelectedAnnotation(context: DrawingContext, annotation: Annotation) =
        match captureResult with
        | Some _ ->
            let box = annotation.BoundingBox
            let local = this.ToControlRect box
            let r =
                Avalonia.Rect(
                    local.X,
                    local.Y,
                    local.Width,
                    local.Height
                )

            // Kawaii Blue #38BDF8.
            let blue = Avalonia.Media.Color.FromArgb(0xFFuy, 0x38uy, 0xBDuy, 0xF8uy)
            let dashPen =
                new Pen(new SolidColorBrush(blue), 2.0, DashStyle = new DashStyle([| 6.0; 4.0 |], 0.0))
            context.DrawRectangle(null, dashPen, r)

            // 4 handle tròn ở góc: nền trắng, viền xanh đậm 2px.
            let handleRadius = 5.0
            let handleFill = Brushes.White
            let handlePen = new Pen(new SolidColorBrush(blue), 2.0)
            let corners =
                [ Avalonia.Point(r.X, r.Y)
                  Avalonia.Point(r.Right, r.Y)
                  Avalonia.Point(r.X, r.Bottom)
                  Avalonia.Point(r.Right, r.Bottom) ]
            for c in corners do
                context.DrawEllipse(handleFill, handlePen, c, handleRadius, handleRadius)
        | None -> ()

    override this.Render(context: DrawingContext) =
        base.Render(context)
        let frameStart = Stopwatch.GetTimestamp()

        // Phủ toàn bộ Bounds bằng brush trong suốt để đảm bảo CaptureCanvas luôn bắt 100% sự kiện chuột
        // trên toàn bộ màn hình, tránh việc click chuột bị lọt xuống ứng dụng phía sau.
        let hitTestBrush = new SolidColorBrush(Avalonia.Media.Color.FromArgb(0uy, 0uy, 150uy, 255uy))
        context.FillRectangle(hitTestBrush, this.Bounds)

        // 11.10 Freeze-Frame: vẽ ảnh chụp đóng băng làm lớp nền (Layer 1.1) trải khớp toàn bộ
        // bề mặt vẽ. Ảnh đã được chụp TRƯỚC khi cửa sổ hiển thị nên các thành phần giao diện
        // tạm thời (menu Taskbar, context menu) vẫn hiển thị nguyên vẹn dù đã mất tiêu điểm.
        match cachedBitmap with
        | Some bitmap ->
            // Khung nguồn = toàn bộ điểm ảnh physical của ảnh chụp; khung đích = toàn bộ bề mặt vẽ.
            match captureResult with
            | Some result ->
                let sourceRect = Avalonia.Rect(0.0, 0.0, float result.Width, float result.Height)
                context.DrawImage(bitmap, sourceRect, this.Bounds)
            | None ->
                let sourceRect = Avalonia.Rect(0.0, 0.0, float bitmap.PixelSize.Width, float bitmap.PixelSize.Height)
                context.DrawImage(bitmap, sourceRect, this.Bounds)
        | None ->
            // Chưa có capture result: vẽ nền xám nhạt để debug.
            let brush = new SolidColorBrush(Avalonia.Media.Color.FromArgb(32uy, 128uy, 128uy, 128uy))
            context.FillRectangle(brush, this.Bounds)

        // Lấy RenderModel từ OverlayState hiện tại.
        let renderModel =
            overlayState
            |> Option.map buildRenderModel
            |> Option.defaultValue {
                VirtualBounds = { X = 0.0; Y = 0.0; Width = this.Bounds.Width; Height = this.Bounds.Height }
                Selection = None
                Annotations = []
                Preview = None
                ToolbarVisible = false
                CurrentTool = SelectionTool
                CanUndo = false
                CanRedo = false
                Cursor = CursorHint.Crosshair
                TextInput = None
                GeometryText = None
            }

        // Vẽ dimming layer.
        this.RenderDimming(context, renderModel.Selection)

        // Vẽ vùng chọn nếu có.
        renderModel.Selection |> Option.iter (fun sel -> this.RenderSelectionOverlay(context, sel))

        // Vẽ huy hiệu thông tin hình học vùng chọn (FR-SEL-12).
        this.RenderGeometryBadge(context, renderModel)

        // Helpers dùng chung cho việc vẽ annotation lên Avalonia DrawingContext (đơn vị control-local DIP).
        let avaloniaColor (color: Color) =
            Avalonia.Media.Color.FromArgb(color.A, color.R, color.G, color.B)

        let annotationPen (style: AnnotationStyle) : Pen =
            let mediaColor = avaloniaColor style.Color
            let brush = new SolidColorBrush(mediaColor)
            let thickness = style.StrokeWidth.Value
            new Pen(brush, thickness)

        let avPoint (p: Point) =
            let c = this.ToControlPoint p
            Avalonia.Point(c.X, c.Y)

        // Vẽ một annotation đã commit hoặc đang preview.
        let drawAnnotation (annotation: Annotation) =
            match annotation.Tool with
            | Tool.Pencil points ->
                PencilPreview.buildGeometry this.ToControlPoint annotation.Style.StrokeWidth.Value points
                |> Option.iter (fun (geometry: Geometry) ->
                    let pen = annotationPen annotation.Style
                    context.DrawGeometry(null, pen, geometry)
                )

            | Tool.Line (startPoint, endPoint) ->
                let pen = annotationPen annotation.Style
                context.DrawLine(pen, avPoint startPoint, avPoint endPoint)

            | Tool.Arrow (startPoint, endPoint, _) ->
                let pen = annotationPen annotation.Style
                let a = avPoint startPoint
                let b = avPoint endPoint
                context.DrawLine(pen, a, b)

                // Vẽ mũi tên ở đầu B theo cùng công thức hình học với Skia renderer.
                // Dùng Avalonia DrawingContext để preview trên UI có cùng hình dạng với committed.
                let dx = b.X - a.X
                let dy = b.Y - a.Y
                let len = Math.Sqrt(dx * dx + dy * dy)
                if len > 1e-6 then
                    let ux = dx / len
                    let uy = dy / len
                    let arrowLength = float annotation.Style.StrokeWidth.Value * 4.0
                    let theta = Math.PI / 6.0 // 30°
                    let cosTheta = Math.Cos(theta)
                    let sinTheta = Math.Sin(theta)

                    let p1 =
                        Avalonia.Point(
                            float (b.X - arrowLength * (ux * cosTheta - uy * sinTheta)),
                            float (b.Y - arrowLength * (ux * sinTheta + uy * cosTheta))
                        )

                    let p2 =
                        Avalonia.Point(
                            float (b.X - arrowLength * (ux * cosTheta + uy * sinTheta)),
                            float (b.Y - arrowLength * (-ux * sinTheta + uy * cosTheta))
                        )

                    context.DrawLine(pen, b, p1)
                    context.DrawLine(pen, b, p2)

            | Tool.Rectangle (startPoint, endPoint, cornerRadius) ->
                let pen = annotationPen annotation.Style
                // Normalize về góc trên-trái vì người dùng có thể kéo ngược hướng.
                let p1 = this.ToControlPoint startPoint
                let p2 = this.ToControlPoint endPoint
                let x = Math.Min(p1.X, p2.X)
                let y = Math.Min(p1.Y, p2.Y)
                let w = Math.Abs(p2.X - p1.X)
                let h = Math.Abs(p2.Y - p1.Y)
                let rect = Avalonia.Rect(x, y, w, h)
                // Giới hạn bo góc để không vượt quá nửa cạnh ngắn hơn.
                let r = Math.Min(cornerRadius, Math.Min(w / 2.0, h / 2.0))
                context.DrawRectangle(null, pen, rect, r, r)

            | Tool.Circle (startPoint, endPoint, aspectLocked) ->
                let pen = annotationPen annotation.Style
                let p1 = this.ToControlPoint startPoint
                let p2 = this.ToControlPoint endPoint
                let x = Math.Min(p1.X, p2.X)
                let y = Math.Min(p1.Y, p2.Y)
                let w = Math.Abs(p2.X - p1.X)
                let h = Math.Abs(p2.Y - p1.Y)
                // aspectLocked từ Ctrl: dùng cạnh ngắn hơn làm width/height → hình tròn.
                let side = Math.Min(w, h)
                let rect =
                    if aspectLocked then
                        Avalonia.Rect(x, y, side, side)
                    else
                        Avalonia.Rect(x, y, w, h)
                context.DrawEllipse(null, pen, rect.Center, rect.Width / 2.0, rect.Height / 2.0)

            | Tool.Marker points ->
                // Marker preview: nét bán trong suốt, độ dày gấp 3, alpha 35%.
                if not (List.isEmpty points) then
                    let thickness = annotation.Style.StrokeWidth.Value * 3.0
                    let mediaColor = avaloniaColor annotation.Style.Color
                    let markerColor = Avalonia.Media.Color.FromArgb(byte (255.0 * 0.35), mediaColor.R, mediaColor.G, mediaColor.B)
                    let brush = new SolidColorBrush(markerColor)
                    let pen = new Pen(brush, thickness)
                    let start = avPoint (List.head points)
                    let mutable current = start
                    for p in List.tail points do
                        let next = avPoint p
                        context.DrawLine(pen, current, next)
                        current <- next

            | Tool.Pixelate (startPoint, endPoint, _) ->
                // Preview: hình chữ nhật mờ bán trong suốt chỉ vùng sẽ pixelate.
                let p1 = this.ToControlPoint startPoint
                let p2 = this.ToControlPoint endPoint
                let x = Math.Min(p1.X, p2.X)
                let y = Math.Min(p1.Y, p2.Y)
                let w = Math.Abs(p2.X - p1.X)
                let h = Math.Abs(p2.Y - p1.Y)
                let rect = Avalonia.Rect(x, y, w, h)
                let brush = new SolidColorBrush(Avalonia.Media.Color.FromArgb(128uy, 0uy, 0uy, 0uy))
                context.DrawRectangle(brush, null, rect)

            | Tool.Text (position, content, alignment) when not (String.IsNullOrWhiteSpace content) ->
                // Text đã commit: vẽ trực tiếp bằng Avalonia FormattedText.
                // Hỗ trợ nhiều dòng (FR-ANN-21): tách theo ký tự xuống dòng.
                let text = content.Trim()
                let fontSize = annotation.Style.FontSize
                if fontSize > 0.0 then
                    let lineHeight = fontSize * 1.2
                    let origin = avPoint position
                    text.Split('\n')
                    |> Array.iteri (fun i line ->
                        let ft =
                            new FormattedText(
                                line,
                                System.Globalization.CultureInfo.CurrentCulture,
                                FlowDirection.LeftToRight,
                                new Typeface(FontFamily.Default, FontStyle.Normal, FontWeight.Normal),
                                fontSize,
                                new SolidColorBrush(avaloniaColor annotation.Style.Color)
                            )

                        let x =
                            match alignment with
                            | TextAlignment.Left -> origin.X
                            | TextAlignment.Center -> origin.X - ft.Width / 2.0
                            | TextAlignment.Right -> origin.X - ft.Width

                        let y = origin.Y + float i * lineHeight
                        context.DrawText(ft, Avalonia.Point(x, y))
                    )

            | Tool.Icon (position, width, height, iconId) ->
                // MVP placeholder: vẽ hình chữ nhật nét đứt với chữ "ICON".
                let p1 = this.ToControlPoint position
                let p2 = this.ToControlPoint { X = position.X + width; Y = position.Y + height }
                let x = p1.X
                let y = p1.Y
                let w = p2.X - p1.X
                let h = p2.Y - p1.Y
                let rect = Avalonia.Rect(x, y, w, h)
                let mediaColor = avaloniaColor annotation.Style.Color
                let dashedPen =
                    let dashStyle = new DashStyle([| 10.0; 5.0 |], 0.0)
                    new Pen(new SolidColorBrush(mediaColor), 2.0, DashStyle = dashStyle)
                context.DrawRectangle(null, dashedPen, rect)

                let label = if String.IsNullOrWhiteSpace iconId then "ICON" else iconId
                let fontSize = Math.Min(w / 4.0, h / 4.0)
                if fontSize > 4.0 then
                    let ft =
                        new FormattedText(
                            label,
                            System.Globalization.CultureInfo.CurrentCulture,
                            FlowDirection.LeftToRight,
                            new Typeface(FontFamily.Default, FontStyle.Normal, FontWeight.Normal),
                            fontSize,
                            new SolidColorBrush(mediaColor)
                        )
                    let textX = rect.Center.X - ft.Width / 2.0
                    let textY = rect.Center.Y - ft.Height / 2.0
                    context.DrawText(ft, Avalonia.Point(textX, textY))

            | Tool.Invert (startPoint, endPoint) ->
                // Invert preview: checkerboard (ô trắng/đen xen kẽ) báo hiệu vùng sẽ bị đảo màu,
                // phân biệt rõ với Pixelate (nền đen mờ). Hiệu ứng đảo bit thực tế được áp dụng
                // trong Skia export renderer bằng SKBlendMode.Difference.
                let p1 = this.ToControlPoint startPoint
                let p2 = this.ToControlPoint endPoint
                let x = Math.Min(p1.X, p2.X)
                let y = Math.Min(p1.Y, p2.Y)
                let w = Math.Abs(p2.X - p1.X)
                let h = Math.Abs(p2.Y - p1.Y)
                let rect = Avalonia.Rect(x, y, w, h)
                let mediaColor = avaloniaColor annotation.Style.Color
                let dashPen = new Pen(new SolidColorBrush(mediaColor), 1.5, DashStyle = new DashStyle([| 6.0; 4.0 |], 0.0))

                let cell = 8.0
                let cols = max 1 (int (Math.Ceiling(w / cell)))
                let rows = max 1 (int (Math.Ceiling(h / cell)))
                let lightBrush = new SolidColorBrush(Avalonia.Media.Color.FromArgb(0x66uy, 0xFFuy, 0xFFuy, 0xFFuy))
                let darkBrush = new SolidColorBrush(Avalonia.Media.Color.FromArgb(0x66uy, 0x00uy, 0x00uy, 0x00uy))
                for r in 0 .. rows - 1 do
                    for c in 0 .. cols - 1 do
                        let brush = if (r + c) % 2 = 0 then lightBrush else darkBrush
                        let cx = x + float c * cell
                        let cy = y + float r * cell
                        let cw = Math.Min(cell, x + w - cx)
                        let ch = Math.Min(cell, y + h - cy)
                        context.FillRectangle(brush, Avalonia.Rect(cx, cy, cw, ch))
                context.DrawRectangle(null, dashPen, rect)

            | Tool.CircleCounter (center, index, radius) ->
                // Huy hiệu số: nền tròn tô màu vẽ, chữ số tương phản theo luminance (FR-ANN-10).
                let c = annotation.Style.Color
                let cp = this.ToControlPoint center
                let cx = cp.X
                let cy = cp.Y
                let r = radius
                let fillBrush = new SolidColorBrush(avaloniaColor c)
                context.DrawEllipse(fillBrush, null, Avalonia.Point(cx, cy), r, r)

                let lightText = c.Luminance() * 255.0 > 150.0
                let textColor =
                    if lightText then
                        Avalonia.Media.Color.FromRgb(0x1Euy, 0x29uy, 0x3Buy)
                    else
                        Avalonia.Media.Color.FromRgb(0xFFuy, 0xFFuy, 0xFFuy)

                let fontSize = radius * 1.1
                if fontSize > 0.0 then
                    let ft =
                        new FormattedText(
                            string index,
                            System.Globalization.CultureInfo.CurrentCulture,
                            FlowDirection.LeftToRight,
                            new Typeface(FontFamily.Default, FontStyle.Normal, FontWeight.Bold),
                            fontSize,
                            new SolidColorBrush(textColor)
                        )
                    context.DrawText(ft, Avalonia.Point(cx - ft.Width / 2.0, cy - ft.Height / 2.0))

            | _ -> ()

        // Clip annotations bên trong capture region để không tràn ra ngoài vùng chọn.
        // Scope riêng: clip chỉ áp dụng cho annotations, không ảnh hưởng toolbar.
        do
            let clipRect =
                match renderModel.Selection with
                | Some sel ->
                    let localBounds = this.ToControlRect sel.Bounds
                    Avalonia.Rect(localBounds.X, localBounds.Y, localBounds.Width, localBounds.Height)
                | None -> Avalonia.Rect(0.0, 0.0, this.Bounds.Width, this.Bounds.Height)

            use _clip = context.PushClip(clipRect)

            // Vẽ annotations đã commit.
            renderModel.Annotations |> List.iter drawAnnotation

            // Vẽ preview annotation đang vẽ.
            renderModel.Preview |> Option.iter drawAnnotation

        // Vẽ khung chọn + handles cho chú thích đang được chọn (FR-ANN-18).
        overlayState
        |> Option.bind (fun s -> s.SelectedAnnotation)
        |> Option.iter (fun ann -> this.RenderSelectedAnnotation(context, ann))

        // Vẽ toolbar.
        this.RenderToolbar(context, renderModel)

        // Vẽ chỉ báo kích thước nổi tạm thời (FR-TB-07).
        match sizeIndicatorText, sizeIndicatorPosition with
        | Some text, Some pos ->
            let badgeText =
                new FormattedText(
                    text,
                    System.Globalization.CultureInfo.CurrentCulture,
                    FlowDirection.LeftToRight,
                    new Typeface(FontFamily.Default, FontStyle.Normal, FontWeight.Bold),
                    14.0,
                    new SolidColorBrush(Avalonia.Media.Color.FromArgb(0xFFuy, 0xFFuy, 0xFFuy, 0xFFuy))
                )
            let paddingX = 8.0
            let paddingY = 4.0
            let badgeRect =
                Avalonia.Rect(
                    pos.X + 12.0,
                    pos.Y + 12.0,
                    badgeText.Width + paddingX * 2.0,
                    badgeText.Height + paddingY * 2.0
                )
            let bgBrush = new SolidColorBrush(Avalonia.Media.Color.FromArgb(0xE0uy, 0x1Euy, 0x29uy, 0x3Buy))
            context.FillRectangle(bgBrush, badgeRect, 8.0f)
            context.DrawText(badgeText, Avalonia.Point(badgeRect.X + paddingX, badgeRect.Y + paddingY))
        | _ -> ()

        // Vẽ tooltip sau cùng để luôn nằm trên mọi thứ (11_11, mục 5.2).
        this.RenderTooltip(context)

        // Tính toán và cập nhật FPS.
        let frameEnd = Stopwatch.GetTimestamp()
        let frameTimeMs = float (frameEnd - frameStart) * 1000.0 / float Stopwatch.Frequency
        this.UpdateFps(frameTimeMs)
