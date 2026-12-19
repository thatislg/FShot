namespace FShot.Platform.Linux.X11

open System
open System.Runtime.InteropServices
open System.Threading
open FShot.Core.Domain
open FShot.Platform.Abstractions.Hotkeys

/// Error handler X11: ghi nhận BadAccess thay vì để Xlib gọi exit(1).
type private X11ErrorHandler = delegate of IntPtr * IntPtr -> int

module private NativeX11Hotkey =
    [<DllImport("libX11.so.6")>]
    extern IntPtr XOpenDisplay(string displayName)

    [<DllImport("libX11.so.6")>]
    extern IntPtr XDefaultRootWindow(IntPtr display)

    [<DllImport("libX11.so.6")>]
    extern byte XKeysymToKeycode(IntPtr display, unativeint keysym)

    [<DllImport("libX11.so.6")>]
    extern int XGrabKey(IntPtr display, int keycode, uint modifiers, IntPtr grabWindow, bool ownerEvents, int pointerMode, int keyboardMode)

    [<DllImport("libX11.so.6")>]
    extern int XUngrabKey(IntPtr display, int keycode, uint modifiers, IntPtr grabWindow)

    [<DllImport("libX11.so.6")>]
    extern int XSync(IntPtr display, bool discard)

    [<DllImport("libX11.so.6")>]
    extern int XPending(IntPtr display)

    [<DllImport("libX11.so.6")>]
    extern int XNextEvent(IntPtr display, IntPtr eventReturn)

    [<DllImport("libX11.so.6")>]
    extern IntPtr XSetErrorHandler(X11ErrorHandler handler)

    [<DllImport("libX11.so.6")>]
    extern int XCloseDisplay(IntPtr display)

/// Phím tắt toàn cục trên X11 bằng XGrabKey.
/// Xem tài liệu 05_02_X11HotkeysAndOverlay.md, mục 1.
type X11GlobalHotkeyService() =

    // Modifier masks của X11.
    let shiftMask = 0x1u
    let lockMask = 0x2u
    let controlMask = 0x4u
    let mod1Mask = 0x8u // Alt
    let mod2Mask = 0x10u // NumLock
    let mod4Mask = 0x40u // Super

    let mutable display: IntPtr = IntPtr.Zero
    let mutable root: IntPtr = IntPtr.Zero
    let mutable disposed = false
    let mutable triggeredCallback: (HotkeyAction -> unit) option = None
    let mutable pendingBindings: HotkeyBinding list = []
    let mutable registered: ((int * uint) * HotkeyAction) list = []
    let mutable listenThread: Thread option = None
    let mutable grabFailed = false

    /// KeySym cho từng LogicalHotkeyKey.
    let keySymOf (key: LogicalHotkeyKey) : unativeint option =
        match key with
        | LogicalHotkeyKey.PrintScreen -> Some 0xFF61un
        | LogicalHotkeyKey.Pause -> Some 0xFF13un
        | LogicalHotkeyKey.Insert -> Some 0xFF63un
        | LogicalHotkeyKey.Delete -> Some 0xFFFFun
        | LogicalHotkeyKey.Home -> Some 0xFF50un
        | LogicalHotkeyKey.End -> Some 0xFF57un
        | LogicalHotkeyKey.PageUp -> Some 0xFF55un
        | LogicalHotkeyKey.PageDown -> Some 0xFF56un
        | LogicalHotkeyKey.ArrowLeft -> Some 0xFF51un
        | LogicalHotkeyKey.ArrowRight -> Some 0xFF53un
        | LogicalHotkeyKey.ArrowUp -> Some 0xFF52un
        | LogicalHotkeyKey.ArrowDown -> Some 0xFF54un
        | LogicalHotkeyKey.Space -> Some 0x20un
        | LogicalHotkeyKey.Enter -> Some 0xFF0Dun
        | LogicalHotkeyKey.Escape -> Some 0xFF1Bun
        | LogicalHotkeyKey.Tab -> Some 0xFF09un
        | LogicalHotkeyKey.Backspace -> Some 0xFF08un
        | LogicalHotkeyKey.Letter c -> Some(unativeint (Char.ToLowerInvariant c))
        | LogicalHotkeyKey.Digit n -> Some(unativeint (0x30 + n))
        | LogicalHotkeyKey.Function n when n >= 1 && n <= 24 -> Some(unativeint (0xFFBE + n - 1))
        | LogicalHotkeyKey.Function _ -> None

    /// Ánh xạ KeyModifiers trung lập → mặt nạ modifier X11.
    let mapModifiers (m: KeyModifiers) : uint =
        let mutable flags = 0u
        if (m &&& KeyModifiers.Ctrl) = KeyModifiers.Ctrl then flags <- flags ||| controlMask
        if (m &&& KeyModifiers.Shift) = KeyModifiers.Shift then flags <- flags ||| shiftMask
        if (m &&& KeyModifiers.Alt) = KeyModifiers.Alt then flags <- flags ||| mod1Mask
        if (m &&& KeyModifiers.Meta) = KeyModifiers.Meta then flags <- flags ||| mod4Mask
        flags

    /// 4 biến thể lock (CapsLock/NumLock) để XGrabKey bắt đúng dù đèn Num/Caps đang bật.
    let lockVariants (baseMod: uint) : uint list =
        [ baseMod; baseMod ||| lockMask; baseMod ||| mod2Mask; baseMod ||| lockMask ||| mod2Mask ]

    let installErrorHandler () =
        grabFailed <- false
        let handler =
            X11ErrorHandler(fun _ errorEvent ->
                // error_event[0] = error code; BadAccess = 10.
                if not (isNull (box errorEvent)) then
                    let code = Marshal.ReadByte(errorEvent)
                    if int code = 10 then grabFailed <- true
                0)
        NativeX11Hotkey.XSetErrorHandler(handler) |> ignore

    let ungrabAll () =
        for ((keycode, modMask), _) in registered do
            NativeX11Hotkey.XUngrabKey(display, keycode, modMask, root) |> ignore
        registered <- []

    let grabBindings (bindings: HotkeyBinding list) : HotkeyRegistrationStatus =
        ungrabAll ()
        installErrorHandler ()
        let failed = ResizeArray<HotkeyAction * string * string>()

        for binding in bindings do
            match keySymOf binding.Parsed.Key with
            | Some keySym ->
                let keycode = int (NativeX11Hotkey.XKeysymToKeycode(display, keySym))
                if keycode = 0 then
                    failed.Add(binding.Action, "<unknown>", "No keycode")
                else
                    let baseMod = mapModifiers binding.Parsed.Modifiers
                    for modMask in lockVariants baseMod do
                        NativeX11Hotkey.XGrabKey(display, keycode, modMask, root, true, 1, 1) |> ignore
                    if not grabFailed then
                        for modMask in lockVariants baseMod do
                            registered <- ((keycode, modMask), binding.Action) :: registered
                    else
                        failed.Add(binding.Action, "<grabbed>", "BadAccess: phím đã bị ứng dụng khác chiếm")
            | None ->
                failed.Add(binding.Action, "<unsupported>", "Unsupported key")

        NativeX11Hotkey.XSync(display, false) |> ignore

        if failed.Count = 0 then HotkeyRegistrationStatus.Registered
        else HotkeyRegistrationStatus.PartiallyRegistered(failed |> Seq.toList)

    /// Vòng lặp lắng nghe KeyPress (poll XPending để không chặn shutdown).
    let listenLoop () =
        // struct XKeyEvent: type(4) + serial(8) + send_event(4) + display(8) + window(8) + root(8) + subwindow(8) + time(8) + x(4)+y(4) + x_root(4)+y_root(4) + state(4) + keycode(4) + same_screen(4)
        let eventSize = 96
        let buffer = Marshal.AllocHGlobal(eventSize)
        try
            while not disposed do
                if NativeX11Hotkey.XPending(display) > 0 then
                    NativeX11Hotkey.XNextEvent(display, buffer) |> ignore
                    let eventType = Marshal.ReadInt32(buffer)
                    if eventType = 2 then // KeyPress
                        let keycode = Marshal.ReadInt32(buffer, 88) // offset keycode
                        let state = Marshal.ReadInt32(buffer, 84) // offset state
                        let modMask = uint32 state &&& 0xFFu
                        registered
                        |> List.tryFind (fun ((kc, mm), _) -> kc = keycode && mm = modMask)
                        |> Option.iter (fun (_, action) ->
                            triggeredCallback |> Option.iter (fun f -> f action))
                else
                    Thread.Sleep 5
        finally
            Marshal.FreeHGlobal(buffer)

    let disposeInternal () =
        if not disposed then
            disposed <- true
            if display <> IntPtr.Zero then
                try ungrabAll () with _ -> ()
                try NativeX11Hotkey.XCloseDisplay(display) |> ignore with _ -> ()
                display <- IntPtr.Zero

    interface IGlobalHotkeyService with
        member this.Start(bindings, onTriggered) =
            if disposed then HotkeyRegistrationStatus.UnsupportedByEnvironment "disposed"
            else
                triggeredCallback <- Some onTriggered
                pendingBindings <- bindings
                display <- NativeX11Hotkey.XOpenDisplay(null)
                if display = IntPtr.Zero then
                    HotkeyRegistrationStatus.UnsupportedByEnvironment "Không mở được X display"
                else
                    root <- NativeX11Hotkey.XDefaultRootWindow(display)
                    let status = grabBindings bindings
                    let t = Thread(ThreadStart(listenLoop))
                    t.IsBackground <- true
                    listenThread <- Some t
                    t.Start()
                    status

        member this.UpdateBindings(bindings) =
            if disposed || display = IntPtr.Zero then HotkeyRegistrationStatus.UnsupportedByEnvironment "not started"
            else grabBindings bindings

        member this.Stop() = disposeInternal ()

        member this.Dispose() = disposeInternal ()
