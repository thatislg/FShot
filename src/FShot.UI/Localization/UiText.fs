namespace FShot.UI.Localization

open System
open System.Globalization
open System.IO
open System.Text.Json

/// Ngôn ngữ hiển thị của giao diện.
/// Xem 11_11_ToolbarHoverAndShortcutHint.md, mục 6.7.
type UiLanguage =
    | Vi
    | En
    | Ja

/// Bảng chữ giao diện dùng chung (tooltip toolbar, ...).
/// Mỗi khoá chuỗi có ba bản: vi, en, ja, đọc từ các file `Localization/vi.json`, `en.json`, `ja.json`
/// nhúng trong assembly. Bản dịch còn trống sẽ tự lùi về tiếng Việt khi tra cứu.
/// Xem 11_12 (mục 2) và 11_13_UI_Localization.md.
module UiText =

    /// Một dòng trong bảng chữ: (vi, en, ja). Chuỗi rỗng nghĩa là chưa dịch.
    type Entry = { Vi: string; En: string; Ja: string }

    /// Khoá chuỗi của toolbar (dùng trong code F#). Các khoá khác được viết thẳng trong
    /// `{l:Tr ...}` (XAML) hoặc lời gọi `Localizer.get` / `Localizer.format` (F#) và được test quét đối chiếu với bảng.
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

    /// Tên tài nguyên nhúng của file bản dịch (xem LogicalName trong FShot.UI.fsproj).
    let resourceName (code: string) = sprintf "FShot.Localization.%s.json" code

    /// Đọc một file bản dịch JSON (cho phép lồng nhau) thành bảng phẳng "a.b.c" → chữ.
    let parseLanguageJson (json: string) : Map<string, string> =
        let rec flatten (prefix: string) (element: JsonElement) : (string * string) list =
            match element.ValueKind with
            | JsonValueKind.Object ->
                element.EnumerateObject()
                |> Seq.toList
                |> List.collect (fun p ->
                    let key = if prefix = "" then p.Name else prefix + "." + p.Name
                    flatten key p.Value)
            | JsonValueKind.String -> [ prefix, element.GetString() ]
            | _ -> []
        use doc = JsonDocument.Parse(json, JsonDocumentOptions(CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true))
        flatten "" doc.RootElement |> Map.ofList

    /// Đọc file bản dịch nhúng; thiếu hoặc lỗi thì trả về bảng rỗng (lúc tra sẽ lùi về khoá).
    let loadEmbeddedLanguage (code: string) : Map<string, string> =
        try
            let assembly = typeof<Entry>.Assembly
            use stream = assembly.GetManifestResourceStream(resourceName code)
            if isNull stream then
                Map.empty
            else
                use reader = new StreamReader(stream)
                parseLanguageJson (reader.ReadToEnd())
        with _ ->
            Map.empty

    /// Gộp ba bảng ngôn ngữ thành bảng khoá → (vi, en, ja).
    let combine (vi: Map<string, string>) (en: Map<string, string>) (ja: Map<string, string>) : Map<string, Entry> =
        let get (m: Map<string, string>) (key: string) = Map.tryFind key m |> Option.defaultValue ""
        [ vi; en; ja ]
        |> Seq.collect (fun m -> m |> Map.toSeq |> Seq.map fst)
        |> Seq.distinct
        |> Seq.map (fun key -> key, { Vi = get vi key; En = get en key; Ja = get ja key })
        |> Map.ofSeq

    /// Bảng chữ của ứng dụng, đọc một lần từ tài nguyên nhúng.
    let table : Map<string, Entry> =
        combine (loadEmbeddedLanguage "vi") (loadEmbeddedLanguage "en") (loadEmbeddedLanguage "ja")

    /// Chọn ngôn ngữ từ giá trị cấu hình (auto / vi / en / ja) và văn hoá của Windows.
    /// "auto": Nhật → Ja, Việt → Vi, Anh và các ngôn ngữ khác → En.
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
            | "vi" -> Vi
            | _ -> En

    /// Tra chuỗi trong một bảng bất kỳ. Chưa dịch → lùi về tiếng Việt; khoá không tồn tại → trả về chính khoá.
    let lookup (source: Map<string, Entry>) (language: UiLanguage) (key: string) : string =
        match Map.tryFind key source with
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

    /// Tra chuỗi trong bảng chữ của ứng dụng.
    let get (language: UiLanguage) (key: string) : string =
        lookup table language key
