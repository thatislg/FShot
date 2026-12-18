module FShot.UI.Tests.LocalizationTests

open System
open System.IO
open System.Text.RegularExpressions
open FShot.Platform.Common.Config
open FShot.UI
open FShot.UI.Localization
open Xunit

// Xem 11_13_UI_Localization.md, mục 6.

/// Thư mục gốc repo (chứa FShot.sln), tìm ngược từ thư mục chạy test.
let private repoRoot =
    let rec up (dir: DirectoryInfo) =
        if isNull dir then failwith "Không tìm thấy FShot.sln"
        elif File.Exists(Path.Combine(dir.FullName, "FShot.sln")) then dir.FullName
        else up dir.Parent
    up (DirectoryInfo(AppContext.BaseDirectory))

let private uiSourceDir = Path.Combine(repoRoot, "src", "FShot.UI")

let private sourceFiles (pattern: string) =
    Directory.GetFiles(uiSourceDir, pattern, SearchOption.AllDirectories)
    |> Array.filter (fun p ->
        let sep = string Path.DirectorySeparatorChar
        not (p.Contains(sep + "obj" + sep)) && not (p.Contains(sep + "bin" + sep)))

let private vietnameseChars =
    Regex("[àáạảãâầấậẩẫăằắặẳẵèéẹẻẽêềếệểễìíịỉĩòóọỏõôồốộổỗơờớợởỡùúụủũưừứựửữỳýỵỷỹđÀÁẠẢÃÂẦẤẬẨẪĂẰẮẶẲẴÈÉẸẺẼÊỀẾỆỂỄÌÍỊỈĨÒÓỌỎÕÔỒỐỘỔỖƠỜỚỢỞỠÙÚỤỦŨƯỪỨỰỬỮỲÝỴỶỸĐ]")

// ---------- Bảng chữ nhúng ----------

[<Fact>]
let ``Bảng chữ được nạp từ file JSON nhúng`` () =
    Assert.True(UiText.table.Count >= 150, sprintf "Chỉ nạp được %d khoá" UiText.table.Count)
    Assert.Equal("Cài đặt F-Shot", UiText.get Vi "settings.title")
    Assert.Equal("F-Shot Settings", UiText.get En "settings.title")
    Assert.Equal("F-Shot 設定", UiText.get Ja "settings.title")

[<Fact>]
let ``JSON lồng nhau được làm phẳng theo dấu chấm`` () =
    let parsed = UiText.parseLanguageJson """{ "a": { "b": "x", "c": { "d": "y" } }, "e": "z" }"""
    Assert.Equal(Some "x", Map.tryFind "a.b" parsed)
    Assert.Equal(Some "y", Map.tryFind "a.c.d" parsed)
    Assert.Equal(Some "z", Map.tryFind "e" parsed)

[<Fact>]
let ``Ba file ngôn ngữ có cùng bộ khoá`` () =
    let keys code = UiText.loadEmbeddedLanguage code |> Map.toSeq |> Seq.map fst |> Set.ofSeq
    let vi = keys "vi"
    Assert.Equal<Set<string>>(vi, keys "en")
    Assert.Equal<Set<string>>(vi, keys "ja")

// ---------- UT-L10N-06: chỗ giữ chỗ ----------

[<Fact>]
let ``UT-L10N-06 số chỗ giữ chỗ giống nhau ở cả ba ngôn ngữ`` () =
    let placeholders (text: string) =
        Regex.Matches(text, @"\{(\d+)\}") |> Seq.map (fun m -> m.Groups[1].Value) |> Set.ofSeq
    for KeyValue (key, entry) in UiText.table do
        let vi = placeholders entry.Vi
        Assert.True((vi = placeholders entry.En), sprintf "%s: en khác vi về {n}" key)
        Assert.True((vi = placeholders entry.Ja), sprintf "%s: ja khác vi về {n}" key)

// ---------- UT-L10N-04: mọi khoá dùng trong XAML và code đều tồn tại ----------

[<Fact>]
let ``UT-L10N-04 mọi khoá trong {l:Tr ...} của file axaml đều có trong bảng`` () =
    let pattern = Regex(@"\{l:Tr\s+([A-Za-z0-9_.]+)")
    let missing =
        sourceFiles "*.axaml"
        |> Array.collect (fun file ->
            pattern.Matches(File.ReadAllText file)
            |> Seq.map (fun m -> Path.GetFileName file, m.Groups[1].Value)
            |> Seq.toArray)
        |> Array.filter (fun (_, key) -> not (UiText.table.ContainsKey key))
    Assert.True(Array.isEmpty missing, sprintf "Khoá không có trong bảng: %A" missing)

[<Fact>]
let ``Mọi khoá trong Localizer.get / format của code F# đều có trong bảng`` () =
    let pattern = Regex(@"Localizer\.(?:get|format)\s+""([^""]+)""")
    let missing =
        sourceFiles "*.fs"
        |> Array.collect (fun file ->
            pattern.Matches(File.ReadAllText file)
            |> Seq.map (fun m -> Path.GetFileName file, m.Groups[1].Value)
            |> Seq.toArray)
        |> Array.filter (fun (_, key) -> not (UiText.table.ContainsKey key))
    Assert.True(Array.isEmpty missing, sprintf "Khoá không có trong bảng: %A" missing)

// ---------- UT-L10N-05: không còn chữ tiếng Việt viết thẳng trong XAML ----------

[<Fact>]
let ``UT-L10N-05 file axaml không còn chữ tiếng Việt viết thẳng`` () =
    let attribute = Regex(@"\b(Text|Content|Header|Title|ToolTip\.Tip|PlaceholderText|OnContent|OffContent)=""([^""]*)""")
    let offenders =
        sourceFiles "*.axaml"
        |> Array.collect (fun file ->
            attribute.Matches(File.ReadAllText file)
            |> Seq.filter (fun m -> vietnameseChars.IsMatch m.Groups[2].Value)
            |> Seq.map (fun m -> Path.GetFileName file, m.Value)
            |> Seq.toArray)
    Assert.True(Array.isEmpty offenders, sprintf "Còn chữ viết thẳng: %A" offenders)

// ---------- Localizer (không đổi ngôn ngữ toàn cục để không ảnh hưởng test chạy song song) ----------

[<Fact>]
let ``Localizer mặc định tiếng Việt và điền tham số`` () =
    Assert.Equal(Vi, Localizer.current ())
    Assert.Equal("Màn hình 2: DELL", Localizer.format "screen.item" [ box 2; box "DELL" ])

[<Fact>]
let ``Font tiếng Nhật được đổi, vi và en giữ font mặc định`` () =
    Assert.True((Localizer.fontFamilyOverride Ja).IsSome)
    Assert.True((Localizer.fontFamilyOverride Vi).IsNone)
    Assert.True((Localizer.fontFamilyOverride En).IsNone)

[<Fact>]
let ``Lỗi cấu hình được dịch kèm đường dẫn`` () =
    let text = ConfigRuntime.describeConfigError (SourceNotFound @"C:\x\config.json")
    Assert.Contains(@"C:\x\config.json", text)
    Assert.Contains("Không tìm thấy", text)
