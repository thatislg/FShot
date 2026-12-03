namespace FShot.UI.SkiaCanvas

open System
open FShot.UI.Localization

/// Bảng màu của toolbar, suy ra từ màu người dùng chọn (UiColor / ContrastUiColor).
/// Xem 11_11_ToolbarHoverAndShortcutHint.md, mục 5.1 và 6.5.
type ToolbarPalette = {
    Background: Avalonia.Media.Color
    Border: Avalonia.Media.Color
    Shadow: Avalonia.Media.Color
    Separator: Avalonia.Media.Color
    HoverFill: Avalonia.Media.Color
    HoverBorder: Avalonia.Media.Color
    PressedFill: Avalonia.Media.Color
    PressedBorder: Avalonia.Media.Color
    ActiveFill: Avalonia.Media.Color
    ActiveHoverFill: Avalonia.Media.Color
    ActiveBorder: Avalonia.Media.Color
    ActiveIcon: Avalonia.Media.Color
    DangerHoverFill: Avalonia.Media.Color
    DangerHoverBorder: Avalonia.Media.Color
    DangerPressedFill: Avalonia.Media.Color
    TooltipBackground: Avalonia.Media.Color
    TooltipText: Avalonia.Media.Color
}

/// Kiểu đường cong chuyển động.
type Easing =
    | Linear
    | EaseOut
    | EaseInOut

/// Màu sắc và chuyển động của toolbar (hàm thuần, test được).
module ToolbarVisuals =

    type AvColor = Avalonia.Media.Color

    // ---------- Màu ----------

    /// Nền toolbar (chưa có tuỳ chỉnh trong Cài đặt — giữ nguyên, mục 5.1 "Nền toolbar").
    let toolbarBackground = AvColor.FromArgb(0xFAuy, 0xFFuy, 0xFDuy, 0xF9uy)
    let toolbarBorder = AvColor.FromRgb(0xE2uy, 0xE8uy, 0xF0uy)
    let toolbarShadow = AvColor.FromArgb(0x1Auy, 0uy, 0uy, 0uy)
    /// Màu icon mặc định (nâu óc chó), dùng khi icon trên nền Active cần màu tối.
    let darkIcon = AvColor.FromRgb(0x3Duy, 0x2Buy, 0x1Fuy)
    let white = AvColor.FromRgb(0xFFuy, 0xFFuy, 0xFFuy)
    let black = AvColor.FromRgb(0uy, 0uy, 0uy)

    let ofCore (c: FShot.Core.Geometry.Color) : AvColor =
        AvColor.FromRgb(c.R, c.G, c.B)

    /// Trộn hai màu đặc: amount = 0 → a, amount = 1 → b.
    let mix (a: AvColor) (b: AvColor) (amount: float) : AvColor =
        let t = Math.Clamp(amount, 0.0, 1.0)
        let ch (x: byte) (y: byte) = byte (Math.Round(float x + (float y - float x) * t))
        AvColor.FromRgb(ch a.R b.R, ch a.G b.G, ch a.B b.B)

    let lighten (c: AvColor) (amount: float) = mix c white amount
    let darken (c: AvColor) (amount: float) = mix c black amount

    /// Độ sáng tương đối theo WCAG.
    let relativeLuminance (c: AvColor) : float =
        let lin (v: byte) =
            let s = float v / 255.0
            if s <= 0.03928 then s / 12.92 else Math.Pow((s + 0.055) / 1.055, 2.4)
        0.2126 * lin c.R + 0.7152 * lin c.G + 0.0722 * lin c.B

    /// Tỉ lệ tương phản WCAG (1..21).
    let contrastRatio (a: AvColor) (b: AvColor) : float =
        let la = relativeLuminance a
        let lb = relativeLuminance b
        (max la lb + 0.05) / (min la lb + 0.05)

    /// Chọn màu chữ/icon (sáng hoặc tối) tương phản tốt hơn với nền.
    let readableOn (background: AvColor) (light: AvColor) (dark: AvColor) : AvColor =
        if contrastRatio background light >= contrastRatio background dark then light else dark

    let private hoverAmount = 0.18
    /// Ngưỡng tối thiểu để nền hover còn phân biệt được với nền toolbar.
    let minHoverContrast = 1.10

    /// Màu dùng để tô hover: U, hoặc phiên bản tối hơn nếu U quá gần nền toolbar (quy tắc phòng vệ).
    let hoverBase (ui: AvColor) : AvColor =
        let opaqueBackground = AvColor.FromRgb(toolbarBackground.R, toolbarBackground.G, toolbarBackground.B)
        let candidates = [ ui; darken ui 0.3; darken ui 0.6; darkIcon ]
        candidates
        |> List.tryFind (fun c -> contrastRatio (mix opaqueBackground c hoverAmount) opaqueBackground >= minHoverContrast)
        |> Option.defaultValue darkIcon

    /// Suy bảng màu từ màu chính và màu tương phản người dùng chọn.
    let derivePalette (uiColor: FShot.Core.Geometry.Color) (contrastUiColor: FShot.Core.Geometry.Color) : ToolbarPalette =
        let u = ofCore uiColor
        let n = AvColor.FromRgb(toolbarBackground.R, toolbarBackground.G, toolbarBackground.B)
        let h = hoverBase u
        let tooltipBg = ofCore contrastUiColor
        {
            Background = toolbarBackground
            Border = toolbarBorder
            Shadow = toolbarShadow
            Separator = toolbarBorder
            HoverFill = mix n h hoverAmount
            HoverBorder = mix n h 0.45
            PressedFill = mix n h 0.30
            PressedBorder = mix n h 0.60
            ActiveFill = u
            ActiveHoverFill = lighten u 0.15
            ActiveBorder = darken u 0.30
            ActiveIcon = readableOn u white darkIcon
            // Nút Hủy: màu cố định vì mang nghĩa cảnh báo (mục 5.1).
            DangerHoverFill = AvColor.FromRgb(0xFFuy, 0xE4uy, 0xE6uy)
            DangerHoverBorder = AvColor.FromRgb(0xFDuy, 0xA4uy, 0xAFuy)
            DangerPressedFill = AvColor.FromRgb(0xFEuy, 0xCDuy, 0xD3uy)
            TooltipBackground = AvColor.FromArgb(0xEBuy, tooltipBg.R, tooltipBg.G, tooltipBg.B)
            TooltipText = readableOn tooltipBg white black
        }

    // ---------- Phóng icon (mục 5.3) ----------

    /// Kích thước icon gốc (px) và hệ số phóng theo trạng thái.
    let baseIconSize = 24.0
    let hoverScale = 28.0 / 24.0
    let pressedScale = 26.0 / 24.0
    let restScale = 1.0

    /// Thời lượng chuyển động (ms).
    let enterDurationMs = 120.0
    let leaveDurationMs = 90.0
    let pressDurationMs = 60.0
    let releaseDurationMs = 90.0

    let ease (easing: Easing) (t: float) : float =
        let t = Math.Clamp(t, 0.0, 1.0)
        match easing with
        | Linear -> t
        | EaseOut -> 1.0 - Math.Pow(1.0 - t, 3.0)
        | EaseInOut -> if t < 0.5 then 4.0 * t * t * t else 1.0 - Math.Pow(-2.0 * t + 2.0, 3.0) / 2.0

    /// Giá trị tại thời điểm elapsedMs của chuyển động from → target trong durationMs.
    /// Luôn nằm giữa from và target; hết thời lượng thì đúng bằng target.
    let animatedValue (from: float) (target: float) (elapsedMs: float) (durationMs: float) (easing: Easing) : float =
        if durationMs <= 0.0 || elapsedMs >= durationMs then target
        elif elapsedMs <= 0.0 then from
        else from + (target - from) * ease easing (elapsedMs / durationMs)

    // ---------- Tooltip (mục 6) ----------

    /// Chờ bao lâu trước khi hiện tooltip lần đầu (ms).
    let tooltipDelayMs = 450
    /// Trong khoảng này sau khi tooltip vừa ẩn, rê sang nút khác thì hiện ngay (chế độ "warm", ms).
    let tooltipWarmWindowMs = 600.0
    /// Khoảng cách tooltip ↔ mép toolbar và lề tối thiểu với mép canvas (px).
    let tooltipGap = 6.0
    let tooltipEdgeMargin = 4.0

    /// Font cho tên công cụ: tiếng Nhật ưu tiên font Nhật để chữ không bị lệch.
    let tooltipFontFamily (language: UiLanguage) : string =
        match language with
        | Ja -> "Yu Gothic UI, Meiryo UI, Segoe UI"
        | Vi | En -> "Segoe UI"

    let keycapFontFamily = "Consolas, Segoe UI"
