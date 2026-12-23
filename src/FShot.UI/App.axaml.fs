namespace FShot.UI

open System
open System.Diagnostics
open System.IO
open System.Runtime.InteropServices
open System.Threading
open Avalonia
open Avalonia.Controls
open Avalonia.Controls.ApplicationLifetimes
open Avalonia.Markup.Xaml
open Avalonia.Threading

open FShot.Core.Domain
open FShot.Core.Geometry
open FShot.Platform.Common.Config
open FShot.Platform.Common.Hotkeys
open FShot.Platform.Common.Tray
open FShot.Platform.Abstractions.Platform
open FShot.Platform.Abstractions.Hotkeys
open FShot.Platform.Abstractions.Screen
open FShot.Rendering.Skia.Renderers
open FShot.UI.Cli
open FShot.UI.SkiaCanvas
open FShot.UI.Services
open FShot.UI.Windows
open FShot.UI.Logging
open FShot.UI.Localization
open SkiaSharp

/// Khởi tạo ứng dụng Avalonia, quản lý overlay chụp và tray icon.
type App() =
    inherit Application()

    [<DefaultValue>]
    static val mutable private _captureRequest: CaptureRequest

    static member CaptureRequest
        with get() = App._captureRequest
        and set(value) = App._captureRequest <- value

    [<DefaultValue>]
    static val mutable private _isDaemon: bool

    static member IsDaemon
        with get() = App._isDaemon
        and set(value) = App._isDaemon <- value

    [<DefaultValue>]
    static val mutable private _configSnapshot: ConfigSnapshot

    static member ConfigSnapshot
        with get() =
            if box App._configSnapshot = null then
                let cfg = ConfigStore.loadSnapshot()
                App._configSnapshot <- cfg
                cfg
            else
                App._configSnapshot
        and set(value) = App._configSnapshot <- value

    [<DefaultValue>]
    static val mutable private _singleInstanceLease: IDisposable

    static member SingleInstanceLease
        with get() = App._singleInstanceLease
        and set(value) = App._singleInstanceLease <- value

    /// Bộ dịch vụ nền tảng đang dùng (Win32 / Linux), do Composition Root (Program.fs) gắn khi khởi động.
    /// Ủy quyền sang PlatformRuntime để các Window biên dịch trước App truy cập được (không forward-ref).
    static member Platform
        with get() = PlatformRuntime.current()
        and set(value) = PlatformRuntime.initialize value

    [<DefaultValue>]
    static val mutable private _ipcCancellation: CancellationTokenSource

    static member IpcCancellation
        with get() = App._ipcCancellation
        and set(value) = App._ipcCancellation <- value

    [<DefaultValue>]
    static val mutable private _openSettingsOnStartup: bool

    /// Khi true, app mở cửa sổ cài đặt thay vì overlay/daemon (lệnh `fshot config`).
    static member OpenSettingsOnStartup
        with get() = App._openSettingsOnStartup
        and set(value) = App._openSettingsOnStartup <- value

    let mutable currentOverlay: CaptureOverlayWindow option = None
    let mutable trayService: TrayIconService option = None
    let mutable desktopLifetime: IClassicDesktopStyleApplicationLifetime option = None
    let mutable notificationService: NotificationService option = None
    let mutable configWatcher: FileSystemWatcher option = None
    let mutable abortSubscription: obj option = None
    let mutable exportSubscription: obj option = None

    /// Giải phóng tài nguyên tập trung khi thoát ứng dụng.
    member private this.DisposeResources() =
        FShotLog.write "[AppLifecycle] Disposing resources"
        abortSubscription |> Option.iter (fun d ->
            try
                let t = d.GetType()
                let remove = t.GetMethod("RemoveHandler")
                if not (isNull remove) then
                    remove.Invoke(d, [| box (d) |]) |> ignore
            with _ -> ())
        abortSubscription <- None
        exportSubscription |> Option.iter (fun d ->
            try
                let t = d.GetType()
                let remove = t.GetMethod("RemoveHandler")
                if not (isNull remove) then
                    remove.Invoke(d, [| box (d) |]) |> ignore
            with _ -> ())
        exportSubscription <- None
        trayService |> Option.iter (fun t -> t.Dispose())
        trayService <- None
        App.Platform.Hotkeys.Dispose()
        configWatcher |> Option.iter (fun w ->
            try w.Dispose() with _ -> ())
        configWatcher <- None
        notificationService |> Option.iter (fun n -> n.Dispose())
        notificationService <- None
        match App.IpcCancellation with
        | null -> ()
        | cts ->
            try cts.Cancel() with _ -> ()
            try cts.Dispose() with _ -> ()
            App.IpcCancellation <- null
        match App.SingleInstanceLease with
        | null -> ()
        | lease ->
            try lease.Dispose() with _ -> ()
            App.SingleInstanceLease <- null

    /// Mở cửa sổ cài đặt (Config Editor) — FR-SYS-006.
    let showSettingsWindow () =
        Dispatcher.UIThread.InvokeAsync(fun () ->
            try
                let settings = SettingsWindow()
                settings.Show()
                FShotLog.write "[Tray] Settings window opened"
            with ex ->
                FShotLog.writeEx "[Tray] Show settings window failed" ex
        ) |> ignore

    /// Mở thư mục lưu ảnh chụp trong Windows Explorer (FR-SYS-007).
    let openSaveFolder () =
        let config = ConfigStore.loadSnapshot()
        match config.SaveOptions.Path with
        | Some path ->
            try
                // Tự động tạo thư mục nếu chưa tồn tại (FR-SYS-007).
                if not (Directory.Exists path) then Directory.CreateDirectory(path) |> ignore
                App.Platform.FileExplorer.OpenFolder(path) |> ignore
                FShotLog.write (sprintf "[Tray] Opened save folder: %s" path)
            with ex ->
                FShotLog.writeEx "[Tray] Open save folder failed" ex
        | None ->
            FShotLog.write "[Tray] No save path configured"

    /// Hiển thị cửa sổ Thông tin & Phím tắt (FR-SYS-005).
    let showAboutWindow () =
        Dispatcher.UIThread.InvokeAsync(fun () ->
            try
                let about = AboutWindow()
                about.Show()
            with ex ->
                FShotLog.writeEx "[Tray] Show about window failed" ex
        ) |> ignore

    /// Tạo và mở `CaptureOverlayWindow` tức thì (0ms) từ `CaptureResult` đã chụp đóng băng.
    let openPreCapturedOverlay
        (desktop: IClassicDesktopStyleApplicationLifetime)
        (screen: ScreenInfo)
        (captureResult: CaptureResult) =
        async {
            let createTask =
                Dispatcher.UIThread.InvokeAsync(fun () ->
                    let overlay = CaptureOverlayWindow()
                    overlay.ConfigSnapshot <- App.ConfigSnapshot
                    overlay.TargetScreen <- Some screen
                    overlay.CaptureBounds <- Some screen.VirtualBounds
                    desktop.MainWindow <- overlay
                    currentOverlay <- Some overlay

                    overlay.Closed.Add(fun _ ->
                        FShotLog.write "[App] Overlay closed"
                        currentOverlay <- None
                        if App.IsDaemon then
                            desktop.MainWindow <- null
                            FShotLog.write "[App] Returning to daemon mode"
                        else
                            desktop.Shutdown()
                    )
                    overlay
                )
            let! overlay = createTask.GetTask() |> Async.AwaitTask
            do! overlay.ShowPreCapturedOverlayAsync(screen, captureResult)
            FShotLog.write (sprintf "[App] Pre-captured overlay ready for screen %d (%s)" screen.Index screen.Name)
        }

    /// Giải phóng sớm tham chiếu buffer khi hủy chọn màn hình.
    let clearCaptureBuffers (captures: CaptureResult list) =
        for c in captures do
            if not (isNull c.Pixels) then
                Array.Clear(c.Pixels, 0, c.Pixels.Length)

    /// Xác định màn hình đang chứa con trỏ chuột (fallback Primary -> phần tử đầu).
    let resolveHostScreen (screens: ScreenInfo list) : ScreenInfo =
        App.Platform.Screens.TryGetScreenAtCursor()
        |> Option.bind (fun cursorScreen ->
            screens |> List.tryFind (fun s -> s.Index = cursorScreen.Index))
        |> Option.orElseWith (fun () -> screens |> List.tryFind (fun s -> s.IsPrimary))
        |> Option.defaultWith (fun () -> screens.Head)

    /// Tạo và hiển thị overlay chụp màn hình.
    /// `captureBounds` giới hạn overlay trên một màn hình cụ thể; None = tự điều phối đơn/đa màn hình theo cấu hình.
    let showCaptureOverlay (desktop: IClassicDesktopStyleApplicationLifetime) (request: CaptureRequest) (captureBounds: Rect option) =
        Dispatcher.UIThread.InvokeAsync(fun () ->
            try
                // Nếu overlay đã hiển thị thì chỉ focus lại.
                match currentOverlay with
                | Some overlay when overlay.IsVisible ->
                    overlay.Focus() |> ignore
                    overlay.Activate() |> ignore
                    FShotLog.write "[Tray] Existing overlay focused"
                | _ ->
                    // 11.10 Freeze-Frame: KHÔNG hiển thị/focus/activate cửa sổ trước khi chụp.
                    async {
                        try
                            if request.DelayMs > 0 then
                                do! Async.Sleep request.DelayMs

                            let config = App.ConfigSnapshot
                            let screens = App.Platform.Screens.GetScreens()
                            let captureService = App.Platform.Capture

                            let handleAbort () =
                                notificationService |> Option.iter (fun n ->
                                    n.ShowNotification(CaptureAborted, config.ShowAbortNotification) |> ignore)
                                if not App.IsDaemon then
                                    Dispatcher.UIThread.Post(fun () -> desktop.Shutdown())

                            let handlePermissionDenied () =
                                if OperatingSystem.IsMacOS() then
                                    Dispatcher.UIThread.Post(fun () ->
                                        try
                                            let guide = PermissionGuideWindow()
                                            if not App.IsDaemon then
                                                guide.Closed.Add(fun _ -> desktop.Shutdown())
                                            guide.Show()
                                            guide.Activate() |> ignore
                                        with ex ->
                                            FShotLog.writeEx "[App] Failed to show PermissionGuideWindow" ex
                                    )
                                else
                                    handleAbort ()

                            let captureAndShowScreen (screen: ScreenInfo) =
                                async {
                                    let! capOpt = captureService.CaptureScreenAsync screen.Index
                                    match capOpt with
                                    | Ok captureResult ->
                                        do! openPreCapturedOverlay desktop screen captureResult
                                    | Error CaptureError.UserCancelled ->
                                        FShotLog.write "[App] Screen capture cancelled by user"
                                        handleAbort ()
                                    | Error CaptureError.PermissionDenied ->
                                        FShotLog.write (sprintf "[App] Screen capture permission denied for screen %d" screen.Index)
                                        handlePermissionDenied ()
                                    | Error err ->
                                        FShotLog.write (sprintf "[App] Screen capture failed for screen %d: %A" screen.Index err)
                                }

                            match captureBounds with
                            | Some bounds ->
                                match screens |> List.tryFind (fun s ->
                                    abs (s.VirtualBounds.X - bounds.X) < 0.001 &&
                                    abs (s.VirtualBounds.Y - bounds.Y) < 0.001) with
                                | Some screen ->
                                    do! captureAndShowScreen screen
                                | None ->
                                    // Fallback sang luồng ShowOverlayAsync truyền thống khi không khớp màn hình đơn.
                                    let createTask =
                                        Dispatcher.UIThread.InvokeAsync(fun () ->
                                            let overlay = CaptureOverlayWindow()
                                            overlay.ConfigSnapshot <- config
                                            overlay.CaptureBounds <- Some bounds
                                            desktop.MainWindow <- overlay
                                            currentOverlay <- Some overlay
                                            overlay.Closed.Add(fun _ ->
                                                FShotLog.write "[App] Overlay closed"
                                                currentOverlay <- None
                                                if App.IsDaemon then
                                                    desktop.MainWindow <- null
                                                else
                                                    desktop.Shutdown()
                                            )
                                            overlay
                                        )
                                    let! overlay = createTask.GetTask() |> Async.AwaitTask
                                    do! overlay.ShowOverlayAsync()
                            | None ->
                                match screens with
                                | [] ->
                                    FShotLog.write "[App] No active screens found for capture"
                                | [ singleScreen ] ->
                                    FShotLog.write (sprintf "[App] Single screen (%d): opening overlay directly" singleScreen.Index)
                                    do! captureAndShowScreen singleScreen
                                | multiScreens ->
                                    let mode =
                                        if String.IsNullOrWhiteSpace config.MultiMonitorCaptureMode then "ask"
                                        else config.MultiMonitorCaptureMode.Trim().ToLowerInvariant()
                                    if mode = "cursor" then
                                        let target = resolveHostScreen multiScreens
                                        FShotLog.write (sprintf "[App] Multi-monitor mode=cursor -> screen %d (%s)" target.Index target.Name)
                                        do! captureAndShowScreen target
                                    else
                                        FShotLog.write (sprintf "[App] Multi-monitor mode=ask -> capturing all %d screens before picker" multiScreens.Length)
                                        let! allOpt = captureService.CaptureAllScreensAsync()
                                        match allOpt with
                                        | Error CaptureError.UserCancelled ->
                                            FShotLog.write "[App] CaptureAllScreens cancelled by user"
                                            handleAbort ()
                                        | Error CaptureError.PermissionDenied ->
                                            FShotLog.write "[App] CaptureAllScreens permission denied"
                                            handlePermissionDenied ()
                                        | Error err ->
                                            FShotLog.write (sprintf "[App] CaptureAllScreens failed: %A; falling back to cursor screen" err)
                                            let target = resolveHostScreen multiScreens
                                            do! captureAndShowScreen target
                                        | Ok captures ->
                                            let paired =
                                                multiScreens
                                                |> List.choose (fun s ->
                                                    captures
                                                    |> List.tryFind (fun c -> c.ScreenIndex = s.Index)
                                                    |> Option.map (fun c -> s, c))

                                            match paired with
                                            | [] ->
                                                clearCaptureBuffers captures
                                                FShotLog.write "[App] CaptureAllScreens returned no matching screens"
                                            | [ (singleS, singleC) ] ->
                                                do! openPreCapturedOverlay desktop singleS singleC
                                            | _ ->
                                                let hostScreen = resolveHostScreen (paired |> List.map fst)
                                                let! pickerTask =
                                                    Dispatcher.UIThread.InvokeAsync(fun () ->
                                                        let picker = ScreenPickerWindow()
                                                        desktop.MainWindow <- picker
                                                        picker
                                                    ).GetTask() |> Async.AwaitTask

                                                let! outcome = pickerTask.ShowPickerAsync(paired, hostScreen, config)
                                                match outcome with
                                                | ScreenSelected (chosenScreen, chosenCapture) ->
                                                    let unused =
                                                        captures |> List.filter (fun c -> c.ScreenIndex <> chosenScreen.Index)
                                                    clearCaptureBuffers unused
                                                    do! openPreCapturedOverlay desktop chosenScreen chosenCapture
                                                | Cancelled ->
                                                    clearCaptureBuffers captures
                                                    FShotLog.write "[App] Screen picker cancelled by user"
                                                    if App.IsDaemon then
                                                        desktop.MainWindow <- null
                                                    handleAbort ()
                        with ex ->
                            FShotLog.writeEx "[App] Overlay capture failed" ex
                    }
                    |> Async.Start

                    FShotLog.write "[App] Capture orchestration started"
            with ex ->
                FShotLog.writeEx "[Tray] Show capture overlay failed" ex
        ) |> ignore

    /// Mở overlay chụp cho một màn hình cụ thể từ tray menu (FR-SYS-003).
    /// Overlay sẽ phủ đúng màn hình đó, cho phép chọn vùng, save/copy, và thông báo.
    let captureScreenInteractive (screenIndex: int) =
        Dispatcher.UIThread.InvokeAsync(fun () ->
            try
                match App.Platform.Screens.GetScreens() |> List.tryFind (fun s -> s.Index = screenIndex) with
                | Some screen ->
                    match desktopLifetime with
                    | Some desktop ->
                        let request =
                            { CaptureRequest.Default with
                                Mode = SingleScreen screenIndex
                                OutputTarget = OpenGui }
                        showCaptureOverlay desktop request (Some screen.VirtualBounds)
                        FShotLog.write (sprintf "[Tray] Opening interactive overlay for screen %d: %A" screenIndex screen.VirtualBounds)
                    | None ->
                        FShotLog.write "[Tray] No desktop lifetime available for interactive capture"
                | None ->
                    FShotLog.write (sprintf "[Tray] Screen %d not found for interactive capture" screenIndex)
            with ex ->
                FShotLog.writeEx "[Tray] Interactive screen capture failed" ex
        ) |> ignore

    /// Render và xuất captureResult (lưu file hoặc copy clipboard) kèm thông báo.
    let deliverCaptureResult (config: ConfigSnapshot) (captureResult: CaptureResult) (label: string) =
        async {
            let selection =
                { Selection.Empty with
                    State = Selected
                    Bounds = captureResult.VirtualBounds }
            use exportBitmap = SceneComposer.renderExport captureResult selection []
            let format =
                match config.SaveOptions.Format with
                | Png -> SKEncodedImageFormat.Png
                | Jpg -> SKEncodedImageFormat.Jpeg
            let quality = config.SaveOptions.NormalizedJpegQuality

            match config.SaveOptions.Path with
            | Some savePath ->
                if not (Directory.Exists savePath) then
                    Directory.CreateDirectory(savePath) |> ignore
                let fileName = config.SaveOptions.ResolveFileName(DateTime.Now)
                let fullPath = Path.Combine(savePath, fileName)
                use data = exportBitmap.Encode(format, quality)
                use stream = File.Create(fullPath)
                data.SaveTo(stream)
                stream.Flush()
                FShotLog.write (sprintf "[Capture] %s saved to %s" label fullPath)
                notificationService |> Option.iter (fun n ->
                    n.ShowNotification(CaptureSuccess (Some fullPath), config.ShowDesktopNotification) |> ignore)
            | None ->
                use data = exportBitmap.Encode(SKEncodedImageFormat.Png, 100)
                let pngBytes = data.ToArray()
                let! copyResult = App.Platform.Clipboard.SetImagePngAsync(pngBytes, None)
                FShotLog.write (sprintf "[Capture] %s copied to clipboard: %A" label copyResult)
                match copyResult with
                | Ok () ->
                    notificationService |> Option.iter (fun n ->
                        n.ShowNotification(CopySuccess, config.ShowDesktopNotification) |> ignore)
                | Error err ->
                    FShotLog.write (sprintf "[Capture] %s copy to clipboard FAILED: %A" label err)
        }

    /// Chụp headless một màn hình (không qua overlay) từ tray menu.
    let captureScreenHeadless (screenIndex: int) =
        async {
            try
                FShotLog.write (sprintf "[Tray] Starting headless capture for screen %d" screenIndex)
                let config = ConfigStore.loadSnapshot()
                let captureService = App.Platform.Capture
                let! result = captureService.CaptureScreenAsync screenIndex
                match result with
                | Ok captureResult -> do! deliverCaptureResult config captureResult (sprintf "Screen %d" screenIndex)
                | Error err -> FShotLog.write (sprintf "[Tray] Screen %d headless capture failed: %A" screenIndex err)
            with ex ->
                FShotLog.writeEx "[Tray] Screen capture failed" ex
        } |> Async.Start

    /// Chụp headless toàn bộ Virtual Screen (mọi màn hình).
    let captureFullScreenHeadless () =
        async {
            try
                FShotLog.write "[Hotkey] Starting headless full-screen capture"
                let config = ConfigStore.loadSnapshot()
                let captureService = App.Platform.Capture
                let! result = captureService.CaptureVirtualScreenAsync()
                match result with
                | Ok captureResult -> do! deliverCaptureResult config captureResult "Full screen"
                | Error err -> FShotLog.write (sprintf "[Hotkey] Full-screen capture failed: %A" err)
            with ex ->
                FShotLog.writeEx "[Hotkey] Full-screen capture failed" ex
        } |> Async.Start

    /// Chụp headless màn hình đang chứa con trỏ chuột.
    let captureCursorScreenHeadless () =
        async {
            try
                FShotLog.write "[Hotkey] Starting headless cursor-screen capture"
                let config = ConfigStore.loadSnapshot()
                let captureService = App.Platform.Capture
                let! result = captureService.CaptureCursorScreenAsync()
                match result with
                | Ok captureResult -> do! deliverCaptureResult config captureResult "Cursor screen"
                | Error err -> FShotLog.write (sprintf "[Hotkey] Cursor-screen capture failed: %A" err)
            with ex ->
                FShotLog.writeEx "[Hotkey] Cursor-screen capture failed" ex
        } |> Async.Start

    /// Hiển thị thông báo hủy thao tác chụp (FR-CFG-008).
    member this.ShowAbortNotification () =
        let config = ConfigStore.loadSnapshot()
        notificationService |> Option.iter (fun n ->
            n.ShowNotification(CaptureAborted, config.ShowAbortNotification) |> ignore)

    /// Dispatcher cho phím nóng toàn cục: map hành động sang overlay / headless capture.
    /// Được gọi trên UI Thread (đã dispatch qua Dispatcher.UIThread trong GlobalHotkeyService).
    member private this.DispatchHotkeyAction (action: HotkeyAction) =
        match action with
        | HotkeyAction.CaptureGui ->
            FShotLog.write "[Hotkey] CaptureGui requested"
            match desktopLifetime with
            | Some desktop -> showCaptureOverlay desktop { CaptureRequest.Default with Mode = GuiInteractive } None
            | None -> FShotLog.write "[Hotkey] No desktop lifetime available for capture"
        | HotkeyAction.CaptureFullScreen ->
            FShotLog.write "[Hotkey] CaptureFullScreen requested"
            captureFullScreenHeadless()
        | HotkeyAction.CaptureScreenAtCursor ->
            FShotLog.write "[Hotkey] CaptureScreenAtCursor requested"
            captureCursorScreenHeadless()

    /// Xây dựng danh sách HotkeyBinding từ cấu hình; bỏ qua phím rỗng/tắt,
    /// cảnh báo phím nguy hiểm hoặc không hợp lệ.
    let buildHotkeyBindings (config: AppConfig) : HotkeyBinding list =
        let osKind = App.Platform.Capabilities.Os
        config.Hotkeys
        |> List.choose (fun h ->
            if not h.Enabled || String.IsNullOrWhiteSpace h.Key then
                None
            else
                match HotkeyParser.parse h.Key with
                | Ok parsed when not (HotkeyParser.isDangerous parsed osKind) ->
                    Some { Action = h.Action; Parsed = parsed }
                | Ok _ ->
                    FShotLog.write (sprintf "[Hotkey] Skipped dangerous hotkey '%s' for %A" h.Key h.Action)
                    None
                | Error err ->
                    FShotLog.write (sprintf "[Hotkey] Skipped invalid hotkey '%s' for %A: %s" h.Key h.Action err)
                    None)

    /// Đọc cấu hình và cập nhật danh sách phím nóng đang đăng ký (dynamic rebinding).
    let applyHotkeyConfig () =
        let config = ConfigStore.loadConfig()
        let bindings = buildHotkeyBindings config
        App.Platform.Hotkeys.UpdateBindings(bindings) |> ignore
        FShotLog.write (sprintf "[Hotkey] Applied %d hotkey(s)" (List.length bindings))

    /// Theo dõi thay đổi của config.json để tự động cập nhật cấu hình runtime (không cần restart).
    let startConfigWatcher () =
        try
            let dir = ConfigStore.defaultConfigDir ()
            let watcher = new FileSystemWatcher(dir, "config.json")
            watcher.NotifyFilter <- NotifyFilters.LastWrite ||| NotifyFilters.FileName
            watcher.EnableRaisingEvents <- true
            watcher.Changed.Add(fun _ ->
                FShotLog.write "[Config] config.json changed; reloading runtime config"
                async {
                    do! Async.Sleep 300
                    // Cập nhật snapshot (màu vẽ, độ dày nét mặc định) và rebind phím nóng.
                    App.ConfigSnapshot <- ConfigStore.loadSnapshot()
                    applyHotkeyConfig()
                } |> Async.Start)
            configWatcher <- Some watcher
            FShotLog.write "[Config] Config file watcher started"
        with ex ->
            FShotLog.writeEx "[Config] Failed to start config watcher" ex

    /// Áp dụng lại cấu hình runtime sau khi lưu từ cửa sổ Settings (FR-SYS-011).
    /// Refresh snapshot cache, rebind hotkey toàn cục và đồng bộ khởi động cùng Windows.
    /// Trả về Ok khi thành công, Error kèm lý do khi thất bại (để hiển thị thông báo).
    member this.ApplyConfigAfterSave() : Result<unit, string> =
        try
            // Refresh snapshot để overlay/capture dùng giá trị mới ngay lập tức, không cần restart.
            let snapshot = ConfigStore.loadSnapshot()
            App.ConfigSnapshot <- snapshot

            // Rebind phím nóng toàn cục theo cấu hình mới.
            applyHotkeyConfig()

            // Đồng bộ khởi động cùng hệ thống (StartupLaunch).
            let appConfig = ConfigStore.loadConfig()

            // Đổi ngôn ngữ giao diện ngay (11_13, Q1): chữ trong XAML, menu khay, font đổi theo.
            Localizer.applySetting appConfig.UiLanguage
            match App.Platform.Startup.SetEnabledAsync(appConfig.StartupLaunch) |> Async.RunSynchronously with
            | Ok _ -> FShotLog.write "[Settings] Startup registration synced"
            | Error err -> FShotLog.write (sprintf "[Settings] Startup sync warning: %A" err)

            FShotLog.write "[Settings] Runtime config applied"
            Ok ()
        with ex ->
            FShotLog.writeEx "[Settings] Apply runtime config failed" ex
            Error ex.Message

    /// Đăng ký phím nóng toàn cục (Snipping Tool logic nằm nội bộ trong Win32GlobalHotkeyService).
    member private this.RegisterGlobalHotkey () =
        let bindings = buildHotkeyBindings (ConfigStore.loadConfig())
        let status = App.Platform.Hotkeys.Start(bindings, this.DispatchHotkeyAction)
        match status with
        | HotkeyRegistrationStatus.Registered ->
            FShotLog.write "[Hotkey] Global hotkey service started"
            applyHotkeyConfig()
            startConfigWatcher()
        | HotkeyRegistrationStatus.DelegatedToDesktopPortal ->
            FShotLog.write "[Hotkey] Global hotkey delegated to desktop portal"
            startConfigWatcher()
        | HotkeyRegistrationStatus.PartiallyRegistered failed ->
            FShotLog.write (sprintf "[Hotkey] Partially registered (%d failed): %A" (List.length failed) failed)
            startConfigWatcher()
        | HotkeyRegistrationStatus.UnsupportedByEnvironment reason ->
            FShotLog.write (sprintf "[Hotkey] %s" reason)

    /// Mở hộp thoại Trình phóng nhanh (FR-SYS-004).
    member this.ShowLauncherWindow() =
        Dispatcher.UIThread.InvokeAsync(fun () ->
            try
                LauncherRuntime.startCaptureCallback <- Some (fun (request, bounds) -> this.LaunchCapture request bounds)
                let launcher = LauncherWindow()
                launcher.Show()
                FShotLog.write "[Tray] Launcher window opened"
            with ex ->
                FShotLog.writeEx "[Tray] Show launcher window failed" ex
        ) |> ignore

    /// Kích hoạt chụp theo request từ Trình phóng nhanh.
    /// GUI đi qua overlay (đã xử lý delay nội bộ); headless áp dụng delay trước khi chụp.
    member private this.LaunchCapture (request: CaptureRequest) (bounds: Rect option) =
        match request.Mode with
        | GuiInteractive
        | LastRegion ->
            match desktopLifetime with
            | Some desktop -> showCaptureOverlay desktop request bounds
            | None -> FShotLog.write "[Launcher] No desktop lifetime for GUI capture"
        | FullScreen ->
            async {
                if request.DelayMs > 0 then do! Async.Sleep request.DelayMs
                captureFullScreenHeadless()
            } |> Async.Start
        | SingleScreen idx ->
            async {
                if request.DelayMs > 0 then do! Async.Sleep request.DelayMs
                captureScreenHeadless idx
            } |> Async.Start

    /// Dispatcher cho các lệnh phát sinh từ tray.
    member private this.DispatchTrayCommand (desktop: IClassicDesktopStyleApplicationLifetime) (cmd: TrayCommand) =
        match cmd with
        | GuiCapture ->
            FShotLog.write "[Tray] GuiCapture requested"
            showCaptureOverlay desktop { CaptureRequest.Default with Mode = GuiInteractive } None
        | CaptureScreen index ->
            FShotLog.write (sprintf "[Tray] CaptureScreen %d requested" index)
            captureScreenInteractive index
        | LaunchWithDelay delayMs ->
            FShotLog.write (sprintf "[Tray] LaunchWithDelay %d requested" delayMs)
            async {
                if delayMs > 0 then
                    do! Async.Sleep delayMs
                showCaptureOverlay desktop { CaptureRequest.Default with Mode = GuiInteractive } None
            } |> Async.Start
        | OpenLauncher ->
            FShotLog.write "[Tray] OpenLauncher requested"
            this.ShowLauncherWindow()
        | OpenAbout ->
            FShotLog.write "[Tray] OpenAbout requested"
            showAboutWindow()
        | OpenSettings ->
            FShotLog.write "[Tray] OpenSettings requested"
            showSettingsWindow()
        | OpenSaveFolder ->
            FShotLog.write "[Tray] OpenSaveFolder requested"
            openSaveFolder()
        | Exit ->
            FShotLog.write "[Tray] Exit requested"
            this.DisposeResources()
            desktop.Shutdown()

    /// Xử lý lệnh IPC từ instance thứ hai.
    member private this.HandleIpcCommand (args: string[]) =
        let request = CliParser.parse args
        FShotLog.write (sprintf "[IPC] Handling command: %A" args)
        let isHeadless =
            match request.Mode with
            | FullScreen | SingleScreen _ -> true
            | _ -> false

        match desktopLifetime with
        | Some desktop when request.Mode = GuiInteractive || request.OutputTarget = OpenGui ->
            FShotLog.write "[IPC] Opening GUI overlay from IPC command"
            showCaptureOverlay desktop { CaptureRequest.Default with Mode = request.Mode; DelayMs = request.DelayMs; OutputTarget = request.OutputTarget } None
        | Some _ when isHeadless ->
            // TODO: Chạy headless capture trong nền mà không thoát app daemon.
            FShotLog.write "[IPC] Headless capture commands via IPC not yet implemented"
        | _ ->
            FShotLog.write "[IPC] App not ready or unknown command"

    /// Xử lý lệnh IPC từ instance thứ hai (static entry point, thread-safe).
    static member HandleIpcCommand (args: string[]) =
        match Application.Current with
        | :? App as app ->
            Dispatcher.UIThread.InvokeAsync(fun () -> app.HandleIpcCommand(args)) |> ignore
        | _ ->
            FShotLog.write "[IPC] No running App instance to handle command"

    /// Xử lý lệnh từ D-Bus service `org.fshot.FShot` (FR-SYS-015).
    /// `commandName` là tên method D-Bus ("GuiCapture"/"FullScreenCapture"/"OpenConfig"/"OpenLauncher"),
    /// được tách rời khỏi DU `FShotDbusProtocol.Command` (Linux-only) để App biên dịch được trên Windows.
    member private this.HandleDbusCommand (commandName: string) =
        FShotLog.write (sprintf "[D-Bus] Handling command: %s" commandName)
        match commandName with
        | "GuiCapture" ->
            match desktopLifetime with
            | Some desktop -> showCaptureOverlay desktop { CaptureRequest.Default with Mode = GuiInteractive } None
            | None -> FShotLog.write "[D-Bus] No desktop lifetime for GuiCapture"
        | "FullScreenCapture" ->
            captureFullScreenHeadless()
        | "OpenConfig" ->
            showSettingsWindow()
        | "OpenLauncher" ->
            this.ShowLauncherWindow()
        | _ ->
            FShotLog.write (sprintf "[D-Bus] Unknown command: %s" commandName)

    /// Xử lý lệnh D-Bus (static entry point, thread-safe).
    static member HandleDbusCommand (commandName: string) =
        match Application.Current with
        | :? App as app ->
            Dispatcher.UIThread.InvokeAsync(fun () -> app.HandleDbusCommand commandName) |> ignore
        | _ ->
            FShotLog.write "[D-Bus] No running App instance to handle command"

    member this.InitializeComponent() =
        AvaloniaXamlLoader.Load(this)

    override this.Initialize() =
        this.InitializeComponent()

    /// Chữ menu khay theo ngôn ngữ hiện hành (11_13, mục 3.3).
    static member TrayMenuTextForCurrentLanguage() : TrayMenuText =
        { CaptureGui = Localizer.get "tray.captureGui"
          CaptureScreen = Localizer.get "tray.captureScreen"
          CaptureScreenFormat = Localizer.get "screen.item"
          Launcher = Localizer.get "tray.launcher"
          About = Localizer.get "tray.about"
          Settings = Localizer.get "tray.settings"
          OpenSaveFolder = Localizer.get "tray.openSaveFolder"
          Exit = Localizer.get "tray.exit"
          NoScreen = Localizer.get "screen.none" }

    /// Font toàn app theo ngôn ngữ: tiếng Nhật ưu tiên font có chữ Nhật (11_13, mục 5).
    member private this.ApplyLanguageFont(language: UiLanguage) =
        let key = box "ContentControlThemeFontFamily"
        try
            match Localizer.fontFamilyOverride language with
            | Some family -> this.Resources[key] <- box (Avalonia.Media.FontFamily(family))
            | None -> this.Resources.Remove(key) |> ignore
        with ex ->
            FShotLog.writeEx "[Localization] Apply language font failed" ex

    override this.OnFrameworkInitializationCompleted() =
        FShotLog.write "=== F-Shot UI started ==="

        // Ngôn ngữ giao diện (11_13): đặt trước khi mở cửa sổ nào; đổi lại khi bấm Áp dụng trong Cài đặt.
        let startupConfig = ConfigStore.loadConfig()
        Localizer.applySetting startupConfig.UiLanguage
        this.ApplyLanguageFont(Localizer.current ())
        Localizer.languageChanged.Add(fun language ->
            this.ApplyLanguageFont(language)
            trayService |> Option.iter (fun service -> service.SetMenuText(App.TrayMenuTextForCurrentLanguage())))

        // Nạp cấu hình từ %APPDATA%\FShot\config.json
        let configSnapshot = ConfigStore.loadSnapshot()
        App.ConfigSnapshot <- configSnapshot

        // Đăng ký cầu nối để SettingsWindow có thể yêu cầu áp dụng lại cấu hình khi bấm Apply.
        ConfigRuntime.applyCallback <- Some (fun () -> this.ApplyConfigAfterSave())

        FShotLog.write (sprintf "Config loaded: Tool=%A, Color=%s, Thickness=%.1f, SavePath=%A"
            configSnapshot.DefaultTool
            (configSnapshot.DefaultColor.ToHex())
            configSnapshot.DefaultStrokeWidth.Value
            configSnapshot.SaveOptions.Path)

        // Đồng bộ khởi động cùng hệ thống với cấu hình (FR-CFG-006, FR-WIN-005).
        let appConfig = ConfigStore.loadConfig()
        match App.Platform.Startup.SetEnabledAsync(appConfig.StartupLaunch) |> Async.RunSynchronously with
        | Ok _ -> FShotLog.write "[Startup] Synced startup registration"
        | Error err -> FShotLog.write (sprintf "[Startup] %A" err)

        AppDomain.CurrentDomain.UnhandledException.AddHandler(
            new UnhandledExceptionEventHandler(fun _ e ->
                match e.ExceptionObject with
                | :? exn as ex -> FShotLog.writeEx "Unhandled exception" ex
                | _ -> FShotLog.write (sprintf "Unhandled non-exception: %A" e.ExceptionObject)
            )
        )

        match this.ApplicationLifetime with
        | :? IClassicDesktopStyleApplicationLifetime as desktop ->
            desktopLifetime <- Some desktop

            // Đăng ký sự kiện hệ thống để thoát graceful (P2.03).
            AppDomain.CurrentDomain.ProcessExit.Add(fun _ ->
                FShotLog.write "[AppLifecycle] ProcessExit event received"
                this.DisposeResources()
            )
            Console.CancelKeyPress.Add(fun e ->
                FShotLog.write "[AppLifecycle] CancelKeyPress event received"
                e.Cancel <- true
                this.DisposeResources()
                desktop.Shutdown()
            )

            // Khởi tạo dịch vụ thông báo desktop (toast/balloon fallback).
            notificationService <- Some (new NotificationService())
            FShotLog.write "[App] Notification service initialized"

            let mutable abortSub: obj = null
            let mutable exportSub: obj = null

            // Subscribe abort event từ CaptureCanvas để hiển thị thông báo hủy nếu cấu hình bật.
            // Chỉ subscribe một lần toàn cục để tránh spam notification khi mở overlay nhiều lần.
            CaptureCanvasEvents.AbortRequested.Add(fun () ->
                if App.IsDaemon then
                    this.ShowAbortNotification())
            |> fun d -> abortSub <- d

            abortSubscription <- Some abortSub

            // Subscribe sự kiện xuất ảnh từ CaptureCanvas để phát thông báo desktop.
            CaptureCanvasEvents.ExportCompleted.Add(fun outcome ->
                let config = ConfigStore.loadSnapshot()
                match outcome with
                | Saved path ->
                    notificationService |> Option.iter (fun n ->
                        n.ShowNotification(CaptureSuccess (Some path), config.ShowDesktopNotification) |> ignore)
                    FShotLog.write (sprintf "[App] Export saved notification: %s" path)
                | Copied ->
                    notificationService |> Option.iter (fun n ->
                        n.ShowNotification(CopySuccess, config.ShowDesktopNotification) |> ignore)
                    FShotLog.write "[App] Export copied notification"
                | Failed ->
                    FShotLog.write "[App] Export failed; no success notification")
            |> fun d -> exportSub <- d

            exportSubscription <- Some exportSub

            // Mở cửa sổ cài đặt nếu chạy `fshot config` (FR-CLI-05).
            if App.OpenSettingsOnStartup then
                desktop.ShutdownMode <- ShutdownMode.OnExplicitShutdown
                Dispatcher.UIThread.Post(fun () ->
                    try
                        let settings = SettingsWindow()
                        settings.Closed.Add(fun _ ->
                            this.DisposeResources()
                            desktop.Shutdown())
                        settings.Show()
                    with ex ->
                        FShotLog.writeEx "[App] Open settings on startup failed" ex)
            else
                // Đăng ký tray icon nếu không bị tắt trong cấu hình (FR-CFG-007).
                let appConfig = ConfigStore.loadConfig()
                if appConfig.DisabledTrayIcon then
                    FShotLog.write "[App] Tray icon disabled by configuration"
                    if App.IsDaemon then
                        FShotLog.write "[App] WARNING: daemon mode without tray icon; use global hotkeys or edit config.json to restore"
                        desktop.ShutdownMode <- ShutdownMode.OnExplicitShutdown
                        desktop.MainWindow <- null
                    else
                        showCaptureOverlay desktop App.CaptureRequest None
                else
                    let service = TrayIconService.Create(this, this.DispatchTrayCommand desktop, App.Platform.Screens, App.TrayMenuTextForCurrentLanguage())
                    trayService <- Some service

                    if App.IsDaemon then
                        desktop.ShutdownMode <- ShutdownMode.OnExplicitShutdown
                        desktop.MainWindow <- null
                        FShotLog.write "[App] Daemon mode active: tray icon only"
                    else
                        let request = App.CaptureRequest
                        showCaptureOverlay desktop request None

                // Đăng ký phím nóng toàn cục PrintScreen ở chế độ nền (P2.04, P2.05).
                if App.IsDaemon then
                    this.RegisterGlobalHotkey()

        | _ ->
            FShotLog.write "Unknown application lifetime"

        base.OnFrameworkInitializationCompleted()
