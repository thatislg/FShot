namespace FShot.UI.Cli

open System
open Argu
open Microsoft.FSharp.Quotations
open FShot.Core.Domain
open FShot.UI.Localization


/// Subcommand "gui": mở overlay tương tác để người dùng chọn vùng và chú thích.
type GuiArgs =
    | [<AltCommandLine("-d")>] Delay_Ms of int
    | [<AltCommandLine("-r")>] Raw
    | Print_Geometry

    interface IArgParserTemplate with
        member this.Usage =
            match this with
            | Delay_Ms _ -> Localizer.get "cli.arg.delay"
            | Raw -> Localizer.get "cli.arg.raw"
            | Print_Geometry -> Localizer.get "cli.arg.printGeometry"

/// Subcommand "full": chụp toàn bộ màn hình hiện tại (headless/direct).
type FullArgs =
    | [<AltCommandLine("-p")>] Path of string
    | [<AltCommandLine("-c")>] Clipboard
    | [<AltCommandLine("-d")>] Delay_Ms of int
    | [<AltCommandLine("-r")>] Raw
    | Print_Geometry

    interface IArgParserTemplate with
        member this.Usage =
            match this with
            | Path _ -> Localizer.get "cli.arg.path"
            | Clipboard -> Localizer.get "cli.arg.clipboard"
            | Delay_Ms _ -> Localizer.get "cli.arg.delay"
            | Raw -> Localizer.get "cli.arg.raw"
            | Print_Geometry -> Localizer.get "cli.arg.printGeometry"

/// Subcommand "screen": chụp một màn hình chỉ định theo chỉ số.
/// Chỉ số màn hình được parse thủ công từ raw args để hỗ trợ dạng positional `screen 0`.
type ScreenArgs =
    | [<AltCommandLine("-p")>] Path of string
    | [<AltCommandLine("-c")>] Clipboard
    | [<AltCommandLine("-d")>] Delay_Ms of int
    | [<AltCommandLine("-r")>] Raw
    | Print_Geometry

    interface IArgParserTemplate with
        member this.Usage =
            match this with
            | Path _ -> Localizer.get "cli.arg.path"
            | Clipboard -> Localizer.get "cli.arg.clipboard"
            | Delay_Ms _ -> Localizer.get "cli.arg.delay"
            | Raw -> Localizer.get "cli.arg.raw"
            | Print_Geometry -> Localizer.get "cli.arg.printGeometry"

/// Subcommand "config": mở cửa sổ cài đặt hoặc nhập/xuất cấu hình.
type ConfigArgs =
    | Import_Flameshot
    | Open_Dir
    | Export of string
    | Import of string
    | Reset

    interface IArgParserTemplate with
        member this.Usage =
            match this with
            | Import_Flameshot -> Localizer.get "cli.arg.importFlameshot"
            | Open_Dir -> Localizer.get "cli.arg.openDir"
            | Export _ -> Localizer.get "cli.arg.export"
            | Import _ -> Localizer.get "cli.arg.import"
            | Reset -> Localizer.get "cli.arg.reset"

/// Cây tham số dòng lệnh gốc.
type CliArguments =
    | [<CliPrefix(CliPrefix.None)>] Gui of ParseResults<GuiArgs>
    | [<CliPrefix(CliPrefix.None)>] Full of ParseResults<FullArgs>
    | [<CliPrefix(CliPrefix.None)>] Screen of ParseResults<ScreenArgs>
    | [<CliPrefix(CliPrefix.None)>] Config of ParseResults<ConfigArgs>
    | Version

    interface IArgParserTemplate with
        member this.Usage =
            match this with
            | Gui _ -> Localizer.get "cli.cmd.gui"
            | Full _ -> Localizer.get "cli.cmd.full"
            | Screen _ -> Localizer.get "cli.cmd.screen"
            | Config _ -> Localizer.get "cli.cmd.config"
            | Version -> Localizer.get "cli.cmd.version"

/// Hành động cấu hình headless từ subcommand `config` (P2.43).
type ConfigAction =
    | OpenSaveDir
    | ExportConfig of path: string
    | ImportConfig of path: string
    | ResetConfig

/// Kết quả parse dòng lệnh.
type ParsedCliRequest =
    {
      Mode: CaptureMode
      DelayMs: int
      OutputTarget: OutputTarget
      RunAsDaemon: bool
      AllowMultiple: bool
      OpenSettings: bool
      ImportFlameshotPath: string option
      ConfigAction: ConfigAction option
    }

module CliParser =

    /// Tạo parser. Tạo lúc phân tích (không tạo sẵn khi nạp module) để mô tả trong --help
    /// lấy theo ngôn ngữ đã đặt từ cấu hình (11_13, Q3).
    let createParser () = ArgumentParser.Create<CliArguments>(programName = "fshot")

    /// Phiên bản hiển thị "x.y.z" từ entry assembly — đồng bộ với `<Version>` trong fsproj
    /// (tránh hardcode lệch như trước đây, khi `--version` in `0.1.0` dù fsproj đã `1.0.0`).
    let displayVersion () : string =
        try
            let asm = System.Reflection.Assembly.GetEntryAssembly()
            if isNull asm then "1.0.0"
            else
                let v = asm.GetName().Version
                if isNull v then "1.0.0" else sprintf "%d.%d.%d" v.Major v.Minor v.Build
        with _ -> "1.0.0"

    /// Lấy giá trị delay an toàn (clamp >= 0).
    let private clampDelay (d: int) = max 0 d

    let private tryGetValue (results: ParseResults<FullArgs>) (expr: Expr<string -> FullArgs>) : string option =
        results.GetResults expr |> List.tryHead

    let private tryGetScreenValue (results: ParseResults<ScreenArgs>) (expr: Expr<string -> ScreenArgs>) : string option =
        results.GetResults expr |> List.tryHead

    let private getDelay (results: ParseResults<FullArgs>) : int =
        results.GetResults (<@ FullArgs.Delay_Ms @>) |> List.tryHead |> Option.defaultValue 0 |> clampDelay

    let private getGuiDelay (results: ParseResults<GuiArgs>) : int =
        results.GetResults (<@ GuiArgs.Delay_Ms @>) |> List.tryHead |> Option.defaultValue 0 |> clampDelay

    let private getScreenDelay (results: ParseResults<ScreenArgs>) : int =
        results.GetResults (<@ ScreenArgs.Delay_Ms @>) |> List.tryHead |> Option.defaultValue 0 |> clampDelay

    /// Lấy chỉ số màn hình từ args sau subcommand `screen`.
    /// Ví dụ: `fshot screen 1 -c` → 1.
    let private parseScreenIndex (args: string[]) : int option =
        let screenIndex = Array.tryFindIndex ((=) "screen") args
        match screenIndex with
        | Some i when i + 1 < args.Length ->
            match System.Int32.TryParse args.[i + 1] with
            | true, idx -> Some idx
            | _ -> None
        | _ -> None

    /// Parse mảng args thành ParsedCliRequest.
    /// Nếu args rỗng hoặc không khớp subcommand, mặc định là daemon (tray icon).
    /// Cờ `--allow-multiple` được phát hiện thủ công từ raw args để bỏ qua single-instance.
    let parse (args: string[]) : ParsedCliRequest =
        let allowMultiple = args |> Array.contains "--allow-multiple"
        let filteredArgs = args |> Array.filter (fun a -> not (a.Equals("--allow-multiple", StringComparison.OrdinalIgnoreCase)))

        try
            let parser = createParser ()
            let results = parser.Parse(filteredArgs, ignoreUnrecognized = true, raiseOnUsage = false)

            if results.IsUsageRequested then
                printfn "%s" (parser.PrintUsage())
                System.Environment.Exit(0)

            if results.Contains Version then
                printfn "FShot %s" (displayVersion ())
                System.Environment.Exit(0)

            if results.Contains Gui then
                let gui = results.GetResult Gui
                {
                  Mode = GuiInteractive
                  DelayMs = getGuiDelay gui
                  OutputTarget = OpenGui
                  RunAsDaemon = false
                  AllowMultiple = allowMultiple
                  OpenSettings = false
                  ImportFlameshotPath = None
                  ConfigAction = None
                }
            elif results.Contains Full then
                let full = results.GetResult Full
                let outputTarget =
                    if full.Contains <@ FullArgs.Print_Geometry @> then
                        OutputTarget.PrintGeometry
                    elif full.Contains <@ FullArgs.Raw @> then
                        OutputTarget.Stdout
                    elif full.Contains <@ FullArgs.Clipboard @> then
                        OutputTarget.Clipboard
                    else
                        match tryGetValue full <@ FullArgs.Path @> with
                        | Some p -> OutputTarget.File p
                        | None -> OutputTarget.OpenGui

                {
                  Mode = FullScreen
                  DelayMs = getDelay full
                  OutputTarget = outputTarget
                  RunAsDaemon = false
                  AllowMultiple = allowMultiple
                  OpenSettings = false
                  ImportFlameshotPath = None
                  ConfigAction = None
                }
            elif results.Contains Screen then
                let screen = results.GetResult Screen
                let screenIndex = parseScreenIndex filteredArgs |> Option.defaultValue 0
                let outputTarget =
                    if screen.Contains <@ ScreenArgs.Print_Geometry @> then
                        OutputTarget.PrintGeometry
                    elif screen.Contains <@ ScreenArgs.Raw @> then
                        OutputTarget.Stdout
                    elif screen.Contains <@ ScreenArgs.Clipboard @> then
                        OutputTarget.Clipboard
                    else
                        match tryGetScreenValue screen <@ ScreenArgs.Path @> with
                        | Some p -> OutputTarget.File p
                        | None -> OutputTarget.OpenGui

                {
                  Mode = SingleScreen screenIndex
                  DelayMs = getScreenDelay screen
                  OutputTarget = outputTarget
                  RunAsDaemon = false
                  AllowMultiple = allowMultiple
                  OpenSettings = false
                  ImportFlameshotPath = None
                  ConfigAction = None
                }
            elif results.Contains Config then
                let config = results.GetResult Config
                let importPath =
                    if config.Contains <@ ConfigArgs.Import_Flameshot @> then
                        // Tìm đường dẫn tùy chọn ngay sau --import-flameshot.
                        match filteredArgs |> Array.tryFindIndex (fun a -> a.Equals("--import-flameshot", StringComparison.OrdinalIgnoreCase)) with
                        | Some i when i + 1 < filteredArgs.Length ->
                            let next = filteredArgs[i + 1]
                            if next.StartsWith("-") then None else Some next
                        | _ -> None
                    else
                        None

                // Xác định hành động headless từ `config` (P2.43): --open-dir / --export / --import / --reset.
                let configAction =
                    if config.Contains <@ ConfigArgs.Open_Dir @> then
                        Some ConfigAction.OpenSaveDir
                    elif config.Contains <@ ConfigArgs.Reset @> then
                        Some ConfigAction.ResetConfig
                    elif config.Contains <@ ConfigArgs.Export @> then
                        config.GetResults <@ ConfigArgs.Export @> |> List.tryHead |> Option.map ConfigAction.ExportConfig
                    elif config.Contains <@ ConfigArgs.Import @> then
                        config.GetResults <@ ConfigArgs.Import @> |> List.tryHead |> Option.map ConfigAction.ImportConfig
                    else
                        None

                {
                  Mode = GuiInteractive
                  DelayMs = 0
                  OutputTarget = OpenGui
                  RunAsDaemon = false
                  AllowMultiple = allowMultiple
                  OpenSettings = configAction.IsNone
                  ImportFlameshotPath = importPath
                  ConfigAction = configAction
                }
            else
                // Mặc định: chạy nền với tray icon.
                {
                  Mode = GuiInteractive
                  DelayMs = 0
                  OutputTarget = OpenGui
                  RunAsDaemon = true
                  AllowMultiple = allowMultiple
                  OpenSettings = false
                  ImportFlameshotPath = None
                  ConfigAction = None
                }
        with
        | :? ArguParseException as ex ->
            printfn "%s" ex.Message
            System.Environment.Exit(1)
            // never reached
            { Mode = GuiInteractive; DelayMs = 0; OutputTarget = OpenGui; RunAsDaemon = true; AllowMultiple = allowMultiple; OpenSettings = false; ImportFlameshotPath = None; ConfigAction = None }
        | ex ->
            printfn "%s" (Localizer.format "cli.msg.parseError" [ box ex.Message ])
            System.Environment.Exit(1)
            { Mode = GuiInteractive; DelayMs = 0; OutputTarget = OpenGui; RunAsDaemon = true; AllowMultiple = allowMultiple; OpenSettings = false; ImportFlameshotPath = None; ConfigAction = None }
