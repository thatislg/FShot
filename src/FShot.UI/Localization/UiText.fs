namespace FShot.UI.Localization

open System
open System.Globalization

/// Ngôn ngữ hiển thị của giao diện.
/// Xem 11_11_ToolbarHoverAndShortcutHint.md, mục 6.7.
type UiLanguage =
    | Vi
    | En
    | Ja

/// Bảng chữ giao diện dùng chung (tooltip toolbar, ...).
/// Mỗi khoá chuỗi có ba bản: vi, en, ja. Hiện mới điền tiếng Việt;
/// bản en/ja để trống sẽ tự lùi về tiếng Việt khi tra cứu.
module UiText =

    /// Một dòng trong bảng chữ: (vi, en, ja). Chuỗi rỗng nghĩa là chưa dịch.
    type Entry = { Vi: string; En: string; Ja: string }

    let private vi (text: string) = { Vi = text; En = ""; Ja = "" }

    /// Khoá chuỗi của toolbar. Đặt theo dạng ổn định, không phụ thuộc tên hiển thị.
    module Keys =
        let toolSelection = "toolbar.tool.selection"
        let toolPencil = "toolbar.tool.pencil"
        let toolLine = "toolbar.tool.line"
        let toolArrow = "toolbar.tool.arrow"
        let toolRectangle = "toolbar.tool.rectangle"
        let toolCircle = "toolbar.tool.circle"
        let toolMarker = "toolbar.tool.marker"
        let toolText = "toolbar.tool.text"
        let toolPixelate = "toolbar.tool.pixelate"
        let toolInvert = "toolbar.tool.invert"
        let toolCircleCounter = "toolbar.tool.circleCounter"
        let toolIcon = "toolbar.tool.icon"
        let actionUndo = "toolbar.action.undo"
        let actionRedo = "toolbar.action.redo"
        let actionCopy = "toolbar.action.copy"
        let actionSave = "toolbar.action.save"
        let actionPin = "toolbar.action.pin"
        let actionCancel = "toolbar.action.cancel"
        let hintNothingToUndo = "toolbar.hint.nothingToUndo"
        let hintNothingToRedo = "toolbar.hint.nothingToRedo"

    /// Bảng chữ. Thêm bản dịch bằng cách điền En / Ja cho từng dòng.
    let table : Map<string, Entry> =
        Map.ofList [
            Keys.toolSelection, vi "Chọn vùng"
            Keys.toolPencil, vi "Bút chì"
            Keys.toolLine, vi "Đường thẳng"
            Keys.toolArrow, vi "Mũi tên"
            Keys.toolRectangle, vi "Hình chữ nhật"
            Keys.toolCircle, vi "Hình tròn"
            Keys.toolMarker, vi "Bút dạ quang"
            Keys.toolText, vi "Văn bản"
            Keys.toolPixelate, vi "Làm mờ"
            Keys.toolInvert, vi "Đảo màu"
            Keys.toolCircleCounter, vi "Đánh số"
            Keys.toolIcon, vi "Biểu tượng"
            Keys.actionUndo, vi "Hoàn tác"
            Keys.actionRedo, vi "Làm lại"
            Keys.actionCopy, vi "Sao chép"
            Keys.actionSave, vi "Lưu"
            Keys.actionPin, vi "Ghim lên màn hình"
            Keys.actionCancel, vi "Hủy vùng chọn"
            Keys.hintNothingToUndo, vi "chưa có gì để hoàn tác"
            Keys.hintNothingToRedo, vi "chưa có gì để làm lại"
        ]

    /// Chọn ngôn ngữ từ giá trị cấu hình (auto / vi / en / ja) và văn hoá của Windows.
    /// "auto": Nhật → Ja, Anh → En, Việt → Vi, còn lại tạm thời → Vi.
    let resolveLanguage (configValue: string) (culture: CultureInfo) : UiLanguage =
        let normalized =
            if String.IsNullOrWhiteSpace configValue then "auto"
            else configValue.Trim().ToLowerInvariant()
        match normalized with
        | "vi" -> Vi
        | "en" -> En
        | "ja" -> Ja
        | _ ->
            match culture.TwoLetterISOLanguageName.ToLowerInvariant() with
            | "ja" -> Ja
            | "en" -> En
            | _ -> Vi

    /// Tra chuỗi theo ngôn ngữ. Chưa dịch → lùi về tiếng Việt; khoá không tồn tại → trả về chính khoá.
    let get (language: UiLanguage) (key: string) : string =
        match Map.tryFind key table with
        | None -> key
        | Some entry ->
            let localized =
                match language with
                | Vi -> entry.Vi
                | En -> entry.En
                | Ja -> entry.Ja
            if not (String.IsNullOrWhiteSpace localized) then localized
            elif not (String.IsNullOrWhiteSpace entry.Vi) then entry.Vi
            else key
