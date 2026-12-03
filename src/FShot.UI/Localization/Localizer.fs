namespace FShot.UI.Localization

open System
open System.Collections.Generic
open System.Globalization
open Avalonia
open Avalonia.Markup.Xaml

/// Ngôn ngữ hiện hành của giao diện và cơ chế đổi ngôn ngữ tức thì.
/// Xem 11_13_UI_Localization.md, mục 3 và 4.
module Localizer =

    /// Một thuộc tính Avalonia đang hiển thị chữ theo khoá (giữ tham chiếu yếu tới control).
    type private TrackedText = {
        Target: WeakReference<AvaloniaObject>
        Property: AvaloniaProperty
        Key: string
        Args: obj[]
    }

    // Mặc định tiếng Việt cho tới khi app đọc cấu hình (giữ hành vi cũ, và để test không phụ thuộc máy chạy).
    let mutable private currentLanguage = Vi
    let private changed = Event<UiLanguage>()
    let private tracked = List<TrackedText>()

    /// Ngôn ngữ đang dùng.
    let current () : UiLanguage = currentLanguage

    /// Phát ra sau khi ngôn ngữ đổi (chữ trong XAML đã được cập nhật trước đó).
    let languageChanged : IEvent<UiLanguage> = changed.Publish

    /// Tra chữ theo khoá ở ngôn ngữ hiện hành.
    let get (key: string) : string = UiText.get currentLanguage key

    /// Tra chữ có tham số {0}, {1}...
    let format (key: string) (args: obj list) : string =
        String.Format(CultureInfo.CurrentCulture, get key, List.toArray args)

    let private textFor (key: string) (args: obj[]) =
        if Array.isEmpty args then get key
        else String.Format(CultureInfo.CurrentCulture, get key, args)

    /// Ghi nhận một thuộc tính hiển thị chữ theo khoá để cập nhật khi đổi ngôn ngữ (dùng bởi TrExtension).
    let track (target: AvaloniaObject) (property: AvaloniaProperty) (key: string) (args: obj[]) =
        tracked.Add({ Target = WeakReference<AvaloniaObject>(target); Property = property; Key = key; Args = args })

    /// Chữ cho XAML: tra theo khoá, có thể kèm tham số.
    let text (key: string) (args: obj[]) : string = textFor key args

    /// Cập nhật mọi chữ đang hiển thị; bỏ các control đã bị thu hồi.
    let private refreshTracked () =
        tracked.RemoveAll(fun t ->
            match t.Target.TryGetTarget() with
            | true, target ->
                try
                    target.SetValue(t.Property, textFor t.Key t.Args) |> ignore
                with _ ->
                    ()
                false
            | _ -> true)
        |> ignore

    /// Đổi ngôn ngữ. Phải gọi trên UI thread (hoặc trước khi Avalonia khởi động).
    let setLanguage (language: UiLanguage) =
        if language <> currentLanguage then
            currentLanguage <- language
            refreshTracked ()
            changed.Trigger language

    /// Đổi ngôn ngữ theo giá trị cấu hình UiLanguage ("auto" | "vi" | "en" | "ja").
    let applySetting (uiLanguageSetting: string) =
        setLanguage (UiText.resolveLanguage uiLanguageSetting CultureInfo.CurrentUICulture)

    /// Font ưu tiên cho toàn app theo ngôn ngữ: tiếng Nhật cần font có chữ Nhật (mục 5).
    let fontFamilyOverride (language: UiLanguage) : string option =
        match language with
        | Ja -> Some "Yu Gothic UI, Meiryo UI, Segoe UI"
        | Vi | En -> None

/// Markup extension cho XAML: `Text="{l:Tr settings.title}"`.
/// Trả về chữ ở ngôn ngữ hiện hành và tự cập nhật khi người dùng đổi ngôn ngữ.
/// `Arg0` (tuỳ chọn) điền vào chỗ {0}, ví dụ `{l:Tr about.version, Arg0=0.1.0}`.
type TrExtension(key: string) =
    inherit MarkupExtension()

    new() = TrExtension("")

    member val Key: string = key with get, set
    member val Arg0: string = null with get, set

    override this.ProvideValue(serviceProvider: IServiceProvider) : obj =
        let args = if String.IsNullOrEmpty this.Arg0 then [||] else [| box this.Arg0 |]
        if not (isNull serviceProvider) then
            match serviceProvider.GetService(typeof<IProvideValueTarget>) with
            | :? IProvideValueTarget as target ->
                match target.TargetObject, target.TargetProperty with
                | (:? AvaloniaObject as targetObject), (:? AvaloniaProperty as property) ->
                    Localizer.track targetObject property this.Key args
                | _ -> ()
            | _ -> ()
        box (Localizer.text this.Key args)
