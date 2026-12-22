namespace FShot.UI

open System
open System.Diagnostics
open System.IO
open System.Runtime.InteropServices
open System.Threading
open Avalonia
open Avalonia.Controls.ApplicationLifetimes
open Avalonia.Threading
open FShot.Core.Domain
open FShot.Core.Geometry
#if WINDOWS
open FShot.Platform.Win32
open FShot.Platform.Win32.Capture
#else
#if MACOS
open FShot.Platform.MacOS
#else
open FShot.Platform.Linux
#endif
#endif
open FShot.Platform.Common.Config
open FShot.Platform.Abstractions.Platform
open FShot.Platform.Abstractions.Lifecycle
open FShot.Rendering.Skia.Renderers
open FShot.UI.Cli
open FShot.UI.Logging
open FShot.UI.Localization
open FShot.UI.Services
open SkiaSharp

module Program =

#if WINDOWS
    /// P/Invoke để gắn console của tiến trình cha (PowerShell/CMD) cho ứng dụng GUI SubSystem.
    module private NativeConsole =
        [<DllImport("kernel32.dll", SetLastError = true)>]
        extern bool AttachConsole(uint32 dwProcessId)

        [<DllImport("kernel32.dll", SetLastError = true)>]
        extern bool FreeConsole()

    let private ATTACH_PARENT_PROCESS = 0xFFFFFFFFu

    /// Gắn console của tiến trình cha và điều hướng lại stdout/stderr sang console (FR-WIN-004, FR-SYS-021).
    /// Ứng dụng GUI SubSystem trên Windows mặc định không in text ra PowerShell/CMD; hàm này khắc phục.
    let private tryAttachConsole () : bool =
        try
            if NativeConsole.AttachConsole(ATTACH_PARENT_PROCESS) then
                let stdout = Console.OpenStandardOutput()
                let outWriter = new StreamWriter(stdout, Text.UTF8Encoding(false))
                outWriter.AutoFlush <- true
                Console.SetOut(outWriter)

                let stderr = Console.OpenStandardError()
                let errWriter = new StreamWriter(stderr, Text.UTF8Encoding(false))
                errWriter.AutoFlush <- true
                Console.SetError(errWriter)
                true
            else
                false
        with _ ->
            false
#endif

    [<CompiledName "BuildAvaloniaApp">]
    let buildAvaloniaApp() =
        AppBuilder
            .Configure<App>()
            .UsePlatformDetect()
#if LINUX
            // PL3.01: gắn WmClass (X11) khớp AppId `org.fshot.FShot` để Dock/Menu của GNOME/KDE
            // ghép đúng icon ứng dụng thay vì icon bánh răng mặc định. Wayland `app_id` do
            // Avalonia tự đặt theo tên assembly; khi có `Avalonia.Wayland` backend sẽ đồng bộ sau.
            .With(Avalonia.X11PlatformOptions(WmClass = "org.fshot.FShot"))
#endif
#if DEBUG
            .WithDeveloperTools()
#endif
            .WithInterFont()
            .LogToTrace(areas = Array.empty)

    let runDaemon () : int =
        let app = buildAvaloniaApp()
        App.IsDaemon <- true
        FShotLog.write (sprintf "[Program] Starting daemon mode on Thread ID=%d, Apartment=%A" 
            Threading.Thread.CurrentThread.ManagedThreadId 
            (Threading.Thread.CurrentThread.GetApartmentState()))
        try
            app.StartWithClassicDesktopLifetime([||])
        with ex ->
            FShotLog.writeEx "[Program] Avalonia startup failed" ex
            reraise ()

    let runGui (request: ParsedCliRequest) : int =
        let app = buildAvaloniaApp()
        App.OpenSettingsOnStartup <- request.OpenSettings
        App.CaptureRequest <-
            {
              CaptureRequest.Default with
                  Mode = request.Mode
                  DelayMs = request.DelayMs
                  OutputTarget = request.OutputTarget
            }
        FShotLog.write (sprintf "[Program] Starting GUI mode on Thread ID=%d, Apartment=%A" 
            Threading.Thread.CurrentThread.ManagedThreadId 
            (Threading.Thread.CurrentThread.GetApartmentState()))
        try
            app.StartWithClassicDesktopLifetime([||])
        with ex ->
            FShotLog.writeEx "[Program] Avalonia startup failed" ex
            reraise ()

    /// Chụp màn hình theo CaptureMode và độ trễ, sau đó xuất ra OutputTarget.
    /// Trả về exit code 0 nếu thành công, 1 nếu thất bại.
    let runHeadlessCaptureAsync (request: ParsedCliRequest) : Async<int> =
        async {
            try
                if request.DelayMs > 0 then
                    do! Async.Sleep request.DelayMs

                let captureService = App.Platform.Capture
                let! captureResultOpt =
                    async {
                        let! res =
                            match request.Mode with
                            | FullScreen -> captureService.CaptureCursorScreenAsync()
                            | SingleScreen index -> captureService.CaptureScreenAsync index
                            | _ -> captureService.CaptureCursorScreenAsync()
                        match res with
                        | Ok r -> return Ok r
                        | Error err ->
                            FShotLog.write (sprintf "WindowsCaptureService failed (%A), falling back to StubCaptureService" err)
                            let stubService = new FShot.Platform.Common.Capture.StubCaptureService(App.Platform.Screens) :> ICaptureService
                            return! stubService.CaptureVirtualScreenAsync()
                    }

                match captureResultOpt with
                | Ok captureResult ->
                    let virtualBounds = captureResult.VirtualBounds
                    let selection =
                        {
                          Selection.Empty with
                              State = Selected
                              Bounds =
                                {
                                  X = virtualBounds.X
                                  Y = virtualBounds.Y
                                  Width = virtualBounds.Width
                                  Height = virtualBounds.Height
                                }
                        }

                    use exportBitmap = SceneComposer.renderExport captureResult selection []

                    let exitCode =
                        match request.OutputTarget with
                        | OutputTarget.File path ->
                            let format =
                                if path.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase) ||
                                   path.EndsWith(".jpeg", StringComparison.OrdinalIgnoreCase) then
                                    SKEncodedImageFormat.Jpeg
                                else
                                    SKEncodedImageFormat.Png

                            let config = ConfigStore.loadSnapshot()
                            let quality = config.SaveOptions.NormalizedJpegQuality
                            use data = exportBitmap.Encode(format, quality)
                            use stream = System.IO.File.Create(path)
                            data.SaveTo(stream)
                            stream.Flush()
                            FShotLog.write (sprintf "Headless save succeeded: %s" path)
                            printfn "Saved to %s" path
                            0

                        | OutputTarget.Clipboard ->
                            use data = exportBitmap.Encode(SKEncodedImageFormat.Png, 100)
                            let pngBytes = data.ToArray()
                            let copyResult = App.Platform.Clipboard.SetImagePngAsync(pngBytes, None) |> Async.RunSynchronously
                            FShotLog.write (sprintf "Headless clipboard copy result: %A" copyResult)
                            printfn "Copied to clipboard"
                            0

                        | OutputTarget.Stdout ->
                            use data = exportBitmap.Encode(SKEncodedImageFormat.Png, 100)
                            let bytes = data.ToArray()
                            use stdout = Console.OpenStandardOutput()
                            stdout.Write(bytes, 0, bytes.Length)
                            stdout.Flush()
                            FShotLog.write (sprintf "Headless raw PNG to stdout: %d bytes" bytes.Length)
                            0

                        | OutputTarget.PrintGeometry ->
                            let g = sprintf "%dx%d+%.0f+%.0f"
                                        (int virtualBounds.Width)
                                        (int virtualBounds.Height)
                                        virtualBounds.X
                                        virtualBounds.Y
                            Console.Out.WriteLine(g)
                            FShotLog.write (sprintf "Headless print geometry: %s" g)
                            0

                        | OutputTarget.OpenGui ->
                            FShotLog.write "Headless mode requires -p or -c. Falling back to GUI."
                            // Không thể gọi return! trong expression, nên chạy GUI ở ngoài.
                            -1

                    if exitCode = -1 then
                        return runGui { request with OutputTarget = OutputTarget.OpenGui }
                    else
                        return exitCode

                | Error err ->
                    FShotLog.write (sprintf "Headless capture failed: %A" err)
                    printfn "Capture failed: %A" err
                    return 1
            with ex ->
                FShotLog.writeEx "Headless capture failed" ex
                printfn "Error: %s" ex.Message
                return 1
        }

    /// Thực thi hành động cấu hình headless từ subcommand `config` (P2.43) và trả về exit code.
    let runConfigAction (action: ConfigAction) : int =
        match action with
        | ConfigAction.OpenSaveDir ->
            let cfg = ConfigStore.loadSnapshot()
            match cfg.SaveOptions.Path with
            | Some path ->
                try
                    if not (Directory.Exists path) then Directory.CreateDirectory(path) |> ignore
                    App.Platform.FileExplorer.OpenFolder(path) |> ignore
                    printfn "%s" (Localizer.format "cli.msg.openedSaveDir" [ box path ])
                    0
                with ex ->
                    printfn "%s" (Localizer.format "cli.msg.openDirFailed" [ box ex.Message ])
                    1
            | None ->
                printfn "%s" (Localizer.get "cli.msg.noSaveDir")
                1
        | ConfigAction.ExportConfig path ->
            match ConfigStore.exportConfigTo path with
            | Ok () ->
                printfn "%s" (Localizer.format "cli.msg.exported" [ box path ])
                0
            | Error err ->
                printfn "%s" (ConfigRuntime.describeConfigError err)
                1
        | ConfigAction.ImportConfig path ->
            match ConfigStore.importConfigFrom path with
            | Ok () ->
                printfn "%s" (Localizer.format "cli.msg.imported" [ box path ])
                0
            | Error err ->
                printfn "%s" (ConfigRuntime.describeConfigError err)
                1
        | ConfigAction.ResetConfig ->
            match ConfigStore.resetConfig() with
            | Ok () ->
                printfn "%s" (Localizer.get "cli.msg.reset")
                0
            | Error err ->
                printfn "%s" (ConfigRuntime.describeConfigError err)
                1

    [<EntryPoint; STAThread>]
    let main argv =
        // Bắt lỗi chưa xử lý ngay từ đầu, trước khi Avalonia khởi tạo App.
        // Handler trong App.OnFrameworkInitializationCompleted đăng ký quá muộn nên lỗi lúc dựng App bị mất dấu.
        AppDomain.CurrentDomain.UnhandledException.Add(fun e ->
            match e.ExceptionObject with
            | :? exn as ex -> FShotLog.writeEx "[Program] Unhandled exception (early handler)" ex
            | other -> FShotLog.write (sprintf "[Program] Unhandled non-exception: %A" other))

        // Gắn console cha để in --help/--version/--raw/--print-geometry ra PowerShell/CMD (FR-WIN-004).
#if WINDOWS
        tryAttachConsole() |> ignore
#endif

        // Composition Root: khởi tạo bộ dịch vụ nền tảng duy nhất (PL1.08).
#if WINDOWS
        App.Platform <- Win32PlatformServices.create(new AvaloniaNotificationService())
#else
#if MACOS
        App.Platform <- MacPlatformServicesFactory.create(new AvaloniaNotificationService())
#else
        App.Platform <- LinuxPlatformServicesFactory.create(new AvaloniaNotificationService())
        // Nối lệnh D-Bus `org.fshot.FShot` (GuiCapture/FullScreenCapture/OpenConfig/OpenLauncher)
        // tới App (FR-SYS-015). `dispatchCommand` trong factory đã marshal sang UI thread, nên
        // handler ở đây chỉ cần chuyển tên method cho App.HandleDbusCommand.
        LinuxPlatformServicesFactory.setCommandHandler (fun cmd ->
            App.HandleDbusCommand(FShot.Platform.Linux.Dbus.FShotDbusProtocol.commandName cmd))
#endif
#endif
        FShotLog.initialize(App.Platform.Paths.LogDir)

        let appConfig = ConfigStore.loadConfig()
        // Ngôn ngữ cho --help và thông báo dòng lệnh (11_13, Q3) — đặt trước khi phân tích tham số.
        Localizer.applySetting appConfig.UiLanguage
        let config = appConfig.ToSnapshot()
        App.ConfigSnapshot <- config
        FShotLog.write (sprintf "Main entry: Config loaded: Tool=%A, Color=%s, Thickness=%.1f, SavePath=%A, Close=%b, Startup=%b, ShowDesktopNotification=%b, ShowAbortNotification=%b, DisabledTrayIcon=%b"
            config.DefaultTool
            (config.DefaultColor.ToHex())
            config.DefaultStrokeWidth.Value
            config.SaveOptions.Path
            config.CloseAfterExport
            appConfig.StartupLaunch
            appConfig.ShowDesktopNotification
            appConfig.ShowAbortNotification
            appConfig.DisabledTrayIcon)
        let request = CliParser.parse argv

        // Ép backend chụp qua cờ CLI (FR-WIN-001, P2.09): --force-gdi hoặc --backend gdi/wgc.
#if WINDOWS
        let forceGdi =
            argv |> Array.exists (fun a -> a.Equals("--force-gdi", StringComparison.OrdinalIgnoreCase))
        if forceGdi then
            CompositeCaptureService.ForceGdi <- true
        else
            match argv |> Array.tryFindIndex (fun a -> a.Equals("--backend", StringComparison.OrdinalIgnoreCase)) with
            | Some i when i + 1 < argv.Length ->
                let v = argv[i + 1].ToLowerInvariant()
                if v = "gdi" then CompositeCaptureService.ForceGdi <- true
                elif v = "wgc" || v = "auto" then CompositeCaptureService.ForceGdi <- false
            | _ -> ()
#endif

        // Nhập cấu hình Flameshot (headless) — FR-WIN-006, FR-SYS-013.
        match request.ImportFlameshotPath with
        | Some path ->
            match FlameshotConfigMigrator.migrateFromFile path with
            | Some cfg ->
                ConfigStore.saveConfig cfg
                FShotLog.write (sprintf "[Config] Imported Flameshot config from %s" path)
                printfn "%s" (Localizer.format "cli.msg.flameshotImported" [ box path ])
            | None ->
                FShotLog.write (sprintf "[Config] Flameshot config not found at %s" path)
                printfn "%s" (Localizer.format "cli.msg.flameshotNotFound" [ box path ])
            System.Environment.Exit(0)
        | None -> ()

        // Hành động cấu hình headless (P2.43): --export / --import / --reset / --open-dir.
        match request.ConfigAction with
        | Some action -> System.Environment.Exit(runConfigAction action)
        | None -> ()

        use cts = new CancellationTokenSource()
        let instanceResult =
            App.Platform.SingleInstance.Enforce(
                argv,
                request.AllowMultiple,
                cts.Token,
                fun msg -> App.HandleIpcCommand msg.Arguments)

        match instanceResult with
        | SingleInstanceResult.FirstInstance lease ->
                FShotLog.write "[Program] First instance: continuing"
                App.SingleInstanceLease <- lease
                App.IpcCancellation <- cts

                let exitCode =
                    if request.RunAsDaemon then
                        runDaemon ()
                    elif request.Mode = GuiInteractive then
                        runGui request
                    else
                        runHeadlessCaptureAsync request |> Async.RunSynchronously
                try cts.Cancel() with _ -> ()
                exitCode
        | SingleInstanceResult.SecondaryInstanceForwarded ->
            FShotLog.write "[Program] Secondary instance: command forwarded; exiting"
            0
        | SingleInstanceResult.MultipleAllowed ->
            FShotLog.write "[Program] Multiple instances allowed"
            let exitCode =
                if request.RunAsDaemon then
                    runDaemon ()
                elif request.Mode = GuiInteractive then
                    runGui request
                else
                    runHeadlessCaptureAsync request |> Async.RunSynchronously
            try cts.Cancel() with _ -> ()
            exitCode
