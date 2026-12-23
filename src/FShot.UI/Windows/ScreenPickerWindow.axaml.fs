namespace FShot.UI.Windows

open System
open System.Diagnostics
open System.Runtime.InteropServices
open System.Threading.Tasks
open Avalonia
open Avalonia.Controls
open Avalonia.Input
open Avalonia.Layout
open Avalonia.Markup.Xaml
open Avalonia.Media
open Avalonia.Media.Imaging
open Avalonia.Threading
open FShot.Core.Domain
open FShot.Core.Geometry
open FShot.Platform.Abstractions.Screen
open FShot.UI.Localization
open FShot.UI.Logging
open SkiaSharp

/// Kết quả người dùng chọn trên `ScreenPickerWindow`.
type ScreenPickerOutcome =
    | ScreenSelected of ScreenInfo * CaptureResult
    | Cancelled

/// Cửa sổ chọn màn hình dạng sơ đồ không gian tương đối với ảnh preview đóng băng.
/// Thiết kế: docs/MultiMonitor_ScreenPicker_And_PerScreen_DPI_Design.md, mục 6.
type ScreenPickerWindow() as this =
    inherit Window()

    let mutable mapCanvas: Canvas option = None
    let mutable subtitleText: TextBlock option = None
    let mutable cards: ScreenCardLayout list = []
    let mutable entries: (ScreenInfo * CaptureResult) list = []
    let mutable cardBorders: Map<int, Border> = Map.empty
    let mutable thumbnails: WriteableBitmap list = []
    let mutable focusedScreenIndex: int = 0
    let mutable accentColor: Avalonia.Media.Color = Avalonia.Media.Color.FromRgb(0x38uy, 0xBDuy, 0xF8uy)
    let mutable outcomeTcs: TaskCompletionSource<ScreenPickerOutcome> option = None
    let mutable decided = false
    let mutable openedTimestamp = 0L

    do
        this.InitializeComponent()
        this.Focusable <- true
        this.Opened.Add(fun _ ->
            openedTimestamp <- Stopwatch.GetTimestamp()
            this.Focus() |> ignore
            this.Activate() |> ignore
            FShotLog.write "[ScreenPickerWindow] Opened"
        )
        this.Closed.Add(fun _ ->
            this.DisposeThumbnails()
            if not decided then
                decided <- true
                outcomeTcs |> Option.iter (fun tcs -> tcs.TrySetResult(Cancelled) |> ignore)
        )
        this.Deactivated.Add(fun _ ->
            // Guard 100ms tránh tự đóng do sự kiện trả focus trễ từ Tray menu.
            if openedTimestamp > 0L then
                let elapsedMs = float (Stopwatch.GetTimestamp() - openedTimestamp) * 1000.0 / float Stopwatch.Frequency
                if elapsedMs > 100.0 && not decided then
                    FShotLog.write (sprintf "[ScreenPickerWindow] Deactivated after %.0f ms -> keeping open until Esc/choice" elapsedMs)
        )

    member private this.InitializeComponent() =
        AvaloniaXamlLoader.Load(this)
        mapCanvas <- Some (this.FindControl<Canvas>("MapCanvas"))
        subtitleText <- Some (this.FindControl<TextBlock>("SubtitleText"))

    member private this.DisposeThumbnails() =
        for bmp in thumbnails do
            try bmp.Dispose() with _ -> ()
        thumbnails <- []

    /// Tạo thumbnail nhẹ (~320px ngang) bằng SkiaSharp trực tiếp từ mảng byte Bgra8888 đóng băng.
    static member private CreateThumbnailBitmap(capture: CaptureResult) : WriteableBitmap option =
        if capture.Width <= 0 || capture.Height <= 0 || capture.Pixels.Length = 0 then
            None
        else
            let maxWidth = 320.0
            let scale = min 1.0 (maxWidth / float capture.Width)
            let targetW = max 1 (int (Math.Round(float capture.Width * scale)))
            let targetH = max 1 (int (Math.Round(float capture.Height * scale)))

            let srcInfo = SKImageInfo(capture.Width, capture.Height, SKColorType.Bgra8888, SKAlphaType.Premul)
            let pin = GCHandle.Alloc(capture.Pixels, GCHandleType.Pinned)
            try
                try
                    use srcBitmap = new SKBitmap()
                    if not (srcBitmap.InstallPixels(srcInfo, pin.AddrOfPinnedObject(), capture.Stride)) then
                        None
                    else
                        let dstInfo = SKImageInfo(targetW, targetH, SKColorType.Bgra8888, SKAlphaType.Premul)
                        let sampling = new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear)
                        use dstBitmap = srcBitmap.Resize(dstInfo, sampling)
                        if isNull dstBitmap then
                            None
                        else
                            let avBmp =
                                new WriteableBitmap(
                                    PixelSize(targetW, targetH),
                                    Avalonia.Vector(96.0, 96.0),
                                    Avalonia.Platform.PixelFormat.Bgra8888,
                                    Avalonia.Platform.AlphaFormat.Premul
                                )
                            use fb = avBmp.Lock()
                            let srcBytes = dstBitmap.Bytes
                            let copyLen = min srcBytes.Length (fb.RowBytes * targetH)
                            Marshal.Copy(srcBytes, 0, fb.Address, copyLen)
                            Some avBmp
                with ex ->
                    FShotLog.writeEx "[ScreenPickerWindow] Failed to create thumbnail" ex
                    None
            finally
                if pin.IsAllocated then
                    pin.Free()

    member private this.ApplyFocusHighlight() =
        let focusedBorder = new SolidColorBrush(accentColor)
        let unfocusedBorder = new SolidColorBrush(Avalonia.Media.Color.FromArgb(0x99uy, 0x47uy, 0x55uy, 0x69uy))
        let focusedBg = new SolidColorBrush(Avalonia.Media.Color.FromArgb(0xFFuy, 0x0Fuy, 0x17uy, 0x2Auy))
        let unfocusedBg = new SolidColorBrush(Avalonia.Media.Color.FromArgb(0xCCuy, 0x0Fuy, 0x17uy, 0x2Auy))

        for KeyValue(idx, border) in cardBorders do
            let isFocused = idx = focusedScreenIndex
            border.BorderBrush <- if isFocused then focusedBorder else unfocusedBorder
            border.BorderThickness <- if isFocused then Thickness(2.5) else Thickness(1.0)
            border.Background <- if isFocused then focusedBg else unfocusedBg

    member private this.SetFocus(screenIndex: int) =
        if cardBorders.ContainsKey screenIndex && focusedScreenIndex <> screenIndex then
            focusedScreenIndex <- screenIndex
            this.ApplyFocusHighlight()

    member private this.CompleteWith(outcome: ScreenPickerOutcome) =
        if not decided then
            decided <- true
            outcomeTcs |> Option.iter (fun tcs -> tcs.TrySetResult(outcome) |> ignore)
            this.Close()

    member private this.ConfirmScreen(screenIndex: int) =
        match entries |> List.tryFind (fun (s, _) -> s.Index = screenIndex) with
        | Some (screen, capture) ->
            FShotLog.write (sprintf "[ScreenPickerWindow] Selected screen %d (%s)" screen.Index screen.Name)
            this.CompleteWith(ScreenSelected (screen, capture))
        | None -> ()

    member private this.OnCloseClick(_sender: obj, _e: Avalonia.Interactivity.RoutedEventArgs) =
        this.CompleteWith(Cancelled)

    member private this.BuildCards(hostScreen: ScreenInfo) =
        match mapCanvas with
        | None -> ()
        | Some canvas ->
            canvas.Children.Clear()
            this.DisposeThumbnails()
            cardBorders <- Map.empty

            let screens = entries |> List.map fst
            let layout = ScreenPickerLayout.computeLayout ScreenPickerLayout.defaultOptions screens
            cards <- layout.Cards
            canvas.Width <- layout.MapWidth
            canvas.Height <- layout.MapHeight

            subtitleText |> Option.iter (fun tb ->
                tb.Text <- Localizer.format "picker.subtitle" [ box screens.Length ]
            )

            let badgeBg = new SolidColorBrush(Avalonia.Media.Color.FromArgb(0xD8uy, 0x0Fuy, 0x17uy, 0x2Auy))
            let primaryBg = new SolidColorBrush(Avalonia.Media.Color.FromArgb(0xE6uy, 0xD9uy, 0x77uy, 0x06uy))
            let cursorBg = new SolidColorBrush(Avalonia.Media.Color.FromArgb(0xE6uy, 0x02uy, 0x84uy, 0xC7uy))

            let makeBadge (text: string) (bg: IBrush) =
                let label =
                    new TextBlock(
                        Text = text,
                        FontSize = 10.5,
                        FontWeight = FontWeight.SemiBold,
                        Foreground = Brushes.White
                    )
                new Border(
                    Background = bg,
                    CornerRadius = CornerRadius(4.0),
                    Padding = Thickness(6.0, 2.0),
                    Child = label
                )

            entries
            |> List.iteri (fun pos (screen, capture) ->
                match layout.Cards |> List.tryFind (fun c -> c.ScreenIndex = screen.Index) with
                | None -> ()
                | Some card ->
                    let cardGrid = new Grid()
                    cardGrid.RowDefinitions.Add(RowDefinition(GridLength.Auto))
                    cardGrid.RowDefinitions.Add(RowDefinition(GridLength.Star))
                    cardGrid.RowDefinitions.Add(RowDefinition(GridLength.Auto))

                    // Header badges
                    let badges = new StackPanel(Orientation = Orientation.Horizontal, Spacing = 4.0, Margin = Thickness(0.0, 0.0, 0.0, 4.0))
                    badges.Children.Add(makeBadge (sprintf "[%d]" (pos + 1)) badgeBg)
                    if screen.IsPrimary then
                        badges.Children.Add(makeBadge (Localizer.get "picker.primaryBadge") primaryBg)
                    if screen.Index = hostScreen.Index then
                        badges.Children.Add(makeBadge (Localizer.get "picker.cursorBadge") cursorBg)
                    Grid.SetRow(badges, 0)
                    cardGrid.Children.Add(badges)

                    // Thumbnail preview
                    let thumbBorder =
                        new Border(
                            CornerRadius = CornerRadius(6.0),
                            ClipToBounds = true,
                            Background = new SolidColorBrush(Avalonia.Media.Color.FromRgb(0x02uy, 0x06uy, 0x17uy))
                        )
                    match ScreenPickerWindow.CreateThumbnailBitmap(capture) with
                    | Some bmp ->
                        thumbnails <- bmp :: thumbnails
                        let img = new Image(Source = bmp, Stretch = Stretch.Uniform)
                        thumbBorder.Child <- img
                    | None -> ()
                    Grid.SetRow(thumbBorder, 1)
                    cardGrid.Children.Add(thumbBorder)

                    // Footer: name + resolution
                    let footer = new StackPanel(Spacing = 1.0, Margin = Thickness(0.0, 5.0, 0.0, 0.0))
                    let nameText =
                        new TextBlock(
                            Text = screen.Name,
                            FontSize = 11.5,
                            FontWeight = FontWeight.SemiBold,
                            Foreground = Brushes.White,
                            TextTrimming = TextTrimming.CharacterEllipsis
                        )
                    let scalePct = int (Math.Round(capture.ScaleFactor.Value * 100.0))
                    let resText =
                        new TextBlock(
                            Text = Localizer.format "picker.resolutionFormat" [ box capture.Width; box capture.Height; box scalePct ],
                            FontSize = 10.5,
                            Foreground = new SolidColorBrush(Avalonia.Media.Color.FromRgb(0x94uy, 0xA3uy, 0xB8uy))
                        )
                    footer.Children.Add(nameText)
                    footer.Children.Add(resText)
                    Grid.SetRow(footer, 2)
                    cardGrid.Children.Add(footer)

                    let border =
                        new Border(
                            Width = card.Bounds.Width,
                            Height = card.Bounds.Height,
                            Padding = Thickness(8.0),
                            CornerRadius = CornerRadius(10.0),
                            Cursor = new Cursor(StandardCursorType.Hand),
                            Child = cardGrid
                        )

                    let screenIdx = screen.Index
                    border.PointerEntered.Add(fun _ -> this.SetFocus(screenIdx))
                    border.PointerPressed.Add(fun e ->
                        if e.GetCurrentPoint(border).Properties.IsLeftButtonPressed then
                            e.Handled <- true
                            this.ConfirmScreen(screenIdx)
                    )

                    Canvas.SetLeft(border, card.Bounds.X)
                    Canvas.SetTop(border, card.Bounds.Y)
                    canvas.Children.Add(border)
                    cardBorders <- Map.add screenIdx border cardBorders
            )

            this.ApplyFocusHighlight()

    /// Định vị cửa sổ tại chính giữa màn hình chứa con trỏ chuột (`hostScreen`).
    member private this.PositionOnHostScreen(hostScreen: ScreenInfo) =
        let hostBounds =
            if OperatingSystem.IsMacOS() then hostScreen.VirtualBounds
            elif hostScreen.PhysicalBounds.Width > 0.0 && hostScreen.PhysicalBounds.Height > 0.0 then hostScreen.PhysicalBounds
            else hostScreen.VirtualBounds

        let scale = if OperatingSystem.IsMacOS() then 1.0 else max 1.0 hostScreen.ScaleFactor.Value
        let winW = if this.Bounds.Width > 0.0 then this.Bounds.Width else 680.0
        let winH = if this.Bounds.Height > 0.0 then this.Bounds.Height else 420.0

        let x = hostBounds.X + (hostBounds.Width - winW * scale) / 2.0
        let y = hostBounds.Y + (hostBounds.Height - winH * scale) / 2.0
        this.Position <- PixelPoint(int (Math.Round x), int (Math.Round y))

    override this.OnKeyDown(e: KeyEventArgs) =
        base.OnKeyDown(e)
        match e.Key with
        | Key.Escape ->
            e.Handled <- true
            this.CompleteWith(Cancelled)
        | Key.Enter
        | Key.Return
        | Key.Space ->
            e.Handled <- true
            this.ConfirmScreen(focusedScreenIndex)
        | Key.Left ->
            e.Handled <- true
            ScreenPickerLayout.findNeighbor FShot.UI.Windows.NavigationDirection.Left focusedScreenIndex cards |> Option.iter this.SetFocus
        | Key.Right ->
            e.Handled <- true
            ScreenPickerLayout.findNeighbor FShot.UI.Windows.NavigationDirection.Right focusedScreenIndex cards |> Option.iter this.SetFocus
        | Key.Up ->
            e.Handled <- true
            ScreenPickerLayout.findNeighbor FShot.UI.Windows.NavigationDirection.Up focusedScreenIndex cards |> Option.iter this.SetFocus
        | Key.Down ->
            e.Handled <- true
            ScreenPickerLayout.findNeighbor FShot.UI.Windows.NavigationDirection.Down focusedScreenIndex cards |> Option.iter this.SetFocus
        | Key.Tab ->
            e.Handled <- true
            ScreenPickerLayout.nextIndex focusedScreenIndex cards |> Option.iter this.SetFocus
        | key ->
            let digitOpt =
                match key with
                | Key.D1 | Key.NumPad1 -> Some 1
                | Key.D2 | Key.NumPad2 -> Some 2
                | Key.D3 | Key.NumPad3 -> Some 3
                | Key.D4 | Key.NumPad4 -> Some 4
                | Key.D5 | Key.NumPad5 -> Some 5
                | Key.D6 | Key.NumPad6 -> Some 6
                | Key.D7 | Key.NumPad7 -> Some 7
                | Key.D8 | Key.NumPad8 -> Some 8
                | Key.D9 | Key.NumPad9 -> Some 9
                | _ -> None
            match digitOpt with
            | Some n when n >= 1 && n <= entries.Length ->
                e.Handled <- true
                let screen, _ = entries.[n - 1]
                this.ConfirmScreen(screen.Index)
            | _ -> ()

    /// Mở `ScreenPickerWindow` và chờ người dùng chọn màn hình hoặc hủy.
    member this.ShowPickerAsync
        (screenEntries: (ScreenInfo * CaptureResult) list,
         hostScreen: ScreenInfo,
         config: ConfigSnapshot)
        : Async<ScreenPickerOutcome> =
        async {
            let tcs = TaskCompletionSource<ScreenPickerOutcome>()
            let uiTask =
                Dispatcher.UIThread.InvokeAsync(fun () ->
                    entries <- screenEntries
                    focusedScreenIndex <- hostScreen.Index
                    outcomeTcs <- Some tcs
                    decided <- false

                    let ui = config.UiColor
                    accentColor <- Avalonia.Media.Color.FromArgb(ui.A, ui.R, ui.G, ui.B)

                    this.BuildCards(hostScreen)
                    this.Show()
                    this.UpdateLayout()
                    this.PositionOnHostScreen(hostScreen)
                    this.Activate() |> ignore
                    this.Focus() |> ignore
                )
            do! uiTask.GetTask() |> Async.AwaitTask
            return! tcs.Task |> Async.AwaitTask
        }
