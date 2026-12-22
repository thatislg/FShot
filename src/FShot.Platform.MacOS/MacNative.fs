namespace FShot.Platform.MacOS

open System.Runtime.InteropServices

/// P/Invoke layer mỏng gọi vào native shim `libfshot_macos.dylib` (C ABI ổn định).
/// Xem tài liệu 01_01_OverviewAndInheritancePolicy.md, mục 4.
module MacNative =

    [<Literal>]
    let private ShimLibrary = "libfshot_macos"

    [<DllImport(ShimLibrary, CallingConvention = CallingConvention.Cdecl)>]
    extern int fshot_macos_shim_version()

    [<DllImport(ShimLibrary, CallingConvention = CallingConvention.Cdecl)>]
    extern nativeint fshot_macos_shim_version_string()

    [<DllImport(ShimLibrary, CallingConvention = CallingConvention.Cdecl)>]
    extern int fshot_macos_has_separate_spaces()

    [<DllImport(ShimLibrary, CallingConvention = CallingConvention.Cdecl)>]
    extern int fshot_macos_has_gui_session()

    [<DllImport(ShimLibrary, CallingConvention = CallingConvention.Cdecl)>]
    extern int fshot_macos_smapp_status()

    [<DllImport(ShimLibrary, CallingConvention = CallingConvention.Cdecl)>]
    extern int fshot_macos_smapp_register()

    [<DllImport(ShimLibrary, CallingConvention = CallingConvention.Cdecl)>]
    extern int fshot_macos_smapp_unregister()

    [<DllImport(ShimLibrary, CallingConvention = CallingConvention.Cdecl)>]
    extern int fshot_macos_clipboard_set_png(byte[] bytes, int length)

    [<DllImport(ShimLibrary, CallingConvention = CallingConvention.Cdecl)>]
    extern int fshot_macos_clipboard_set_text(byte[] utf8NullTerminated)

    [<UnmanagedFunctionPointer(CallingConvention.Cdecl)>]
    type NotificationClickCallback = delegate of nativeint -> unit

    [<DllImport(ShimLibrary, CallingConvention = CallingConvention.Cdecl)>]
    extern int fshot_macos_notification_init(NotificationClickCallback onClick)

    [<DllImport(ShimLibrary, CallingConvention = CallingConvention.Cdecl)>]
    extern int fshot_macos_notification_show(byte[] titleUtf8, byte[] bodyUtf8, byte[] savedFilePathUtf8)

    [<Struct; StructLayout(LayoutKind.Sequential)>]
    type RawMacDisplayInfo =
        val DisplayId: uint32
        val IsPrimary: int32
        val X: float
        val Y: float
        val Width: float
        val Height: float
        val BackingScaleFactor: float
        val SafeAreaTop: float
        val VisibleX: float
        val VisibleY: float
        val VisibleWidth: float
        val VisibleHeight: float

        [<MarshalAs(UnmanagedType.ByValArray, SizeConst = 128)>]
        val NameBytes: byte[]

    [<DllImport(ShimLibrary, CallingConvention = CallingConvention.Cdecl)>]
    extern int fshot_macos_get_displays([<In; Out>] RawMacDisplayInfo[] outDisplays, int maxCount)

    [<DllImport(ShimLibrary, CallingConvention = CallingConvention.Cdecl)>]
    extern int fshot_macos_get_cursor_position(double& outX, double& outY)

    [<DllImport(ShimLibrary, CallingConvention = CallingConvention.Cdecl)>]
    extern int fshot_macos_convert_bgra_to_srgb(
        byte[] srcBgra,
        int width,
        int height,
        int srcStride,
        int srcColorSpace,
        byte[] outBgra,
        int outCapacityBytes,
        int& outStride)

    [<DllImport(ShimLibrary, CallingConvention = CallingConvention.Cdecl)>]
    extern int fshot_macos_capture_display_sck(
        uint32 displayId,
        int physicalWidth,
        int physicalHeight,
        int showsCursor,
        byte[] outBgra,
        int outCapacityBytes,
        int& outWidth,
        int& outHeight,
        int& outStride)

    [<DllImport(ShimLibrary, CallingConvention = CallingConvention.Cdecl)>]
    extern int fshot_macos_capture_display_cg(
        uint32 displayId,
        byte[] outBgra,
        int outCapacityBytes,
        int& outWidth,
        int& outHeight,
        int& outStride)

    [<DllImport(ShimLibrary, CallingConvention = CallingConvention.Cdecl)>]
    extern int fshot_macos_configure_overlay_window(
        nativeint nsWindowHandle,
        double bottomLeftX,
        double bottomLeftY,
        double width,
        double height,
        int makeKey)

    [<UnmanagedFunctionPointer(CallingConvention.Cdecl)>]
    type HotkeyCallback = delegate of uint32 -> unit

    [<DllImport(ShimLibrary, CallingConvention = CallingConvention.Cdecl)>]
    extern int fshot_macos_hotkey_install(HotkeyCallback onTriggered)

    [<DllImport(ShimLibrary, CallingConvention = CallingConvention.Cdecl)>]
    extern int fshot_macos_hotkey_register(
        uint32 hotkeyId,
        uint32 carbonKeyCode,
        uint32 carbonModifiers,
        nativeint& outHotKeyRef)

    [<DllImport(ShimLibrary, CallingConvention = CallingConvention.Cdecl)>]
    extern void fshot_macos_hotkey_unregister(nativeint hotKeyRef)

    [<DllImport(ShimLibrary, CallingConvention = CallingConvention.Cdecl)>]
    extern void fshot_macos_hotkey_uninstall()

    let mutable private pinnedHotkeyCallback: HotkeyCallback option = None

    let mutable private pinnedNotificationCallback: NotificationClickCallback option = None

    /// Trả về phiên bản C ABI của `libfshot_macos.dylib`.
    let getShimVersion () : int =
        fshot_macos_shim_version ()

    /// Trả về chuỗi phiên bản semver (UTF-8) của `libfshot_macos.dylib`.
    let getShimVersionString () : string =
        let ptr = fshot_macos_shim_version_string ()
        if ptr = 0n then
            ""
        else
            match Marshal.PtrToStringUTF8(ptr) with
            | null -> ""
            | s -> s

    /// Trả về `true` nếu macOS bật "Displays have separate Spaces" (mặc định).
    /// Đọc `com.apple.spaces` / `spans-displays` thông qua `NSUserDefaults`.
    let hasSeparateSpaces () : bool =
        fshot_macos_has_separate_spaces () <> 0

    /// Trả về `true` nếu tiến trình hiện tại có gắn GUI WindowServer session.
    let hasGuiSession () : bool =
        fshot_macos_has_gui_session () <> 0

    /// Trạng thái `SMAppService.mainApp` (macOS 13+): 0=chưa đăng ký, 1=enabled, 2=requiresApproval, -1=unsupported.
    let smAppStatus () : int =
        fshot_macos_smapp_status ()

    /// Đăng ký `SMAppService.mainApp` (macOS 13+): 0=OK, 2=requiresApproval, -1=unsupported, -2=error.
    let smAppRegister () : int =
        fshot_macos_smapp_register ()

    /// Hủy đăng ký `SMAppService.mainApp` (macOS 13+): 0=OK, -1=unsupported, -2=error.
    let smAppUnregister () : int =
        fshot_macos_smapp_unregister ()

    /// Ghi dữ liệu ảnh PNG (`public.png`) vào `NSPasteboard.generalPasteboard`.
    let clipboardSetPng (pngBytes: byte[]) : bool =
        if isNull pngBytes || pngBytes.Length = 0 then
            false
        else
            fshot_macos_clipboard_set_png (pngBytes, pngBytes.Length) <> 0

    /// Ghi chuỗi UTF-8 (`public.utf8-plain-text`) vào `NSPasteboard.generalPasteboard`.
    let clipboardSetText (text: string) : bool =
        if isNull text then
            false
        else
            let raw = System.Text.Encoding.UTF8.GetBytes(text)
            let nullTerminated = Array.zeroCreate<byte> (raw.Length + 1)
            System.Array.Copy(raw, nullTerminated, raw.Length)
            fshot_macos_clipboard_set_text nullTerminated <> 0

    let private toUtf8NullTerminated (s: string) : byte[] =
        if isNull s then
            [| 0uy |]
        else
            let raw = System.Text.Encoding.UTF8.GetBytes(s)
            let buf = Array.zeroCreate<byte> (raw.Length + 1)
            System.Array.Copy(raw, buf, raw.Length)
            buf

    /// Khởi tạo `UNUserNotificationCenter` delegate (chỉ khi chạy trong `.app` bundle hợp lệ).
    let notificationInit (onClick: string -> unit) : bool =
        let cb =
            NotificationClickCallback(fun ptr ->
                if ptr <> 0n then
                    match Marshal.PtrToStringUTF8(ptr) with
                    | null
                    | "" -> ()
                    | path -> onClick path)

        pinnedNotificationCallback <- Some cb
        fshot_macos_notification_init cb <> 0

    /// Gửi thông báo native qua `UNUserNotificationCenter` kèm `savedFilePath` trong `userInfo`.
    let notificationShow (title: string) (body: string) (savedFilePath: string option) : bool =
        let titleBytes = toUtf8NullTerminated title
        let bodyBytes = toUtf8NullTerminated body
        let pathBytes =
            match savedFilePath with
            | Some p when not (System.String.IsNullOrWhiteSpace p) -> toUtf8NullTerminated p
            | _ -> [| 0uy |]

        fshot_macos_notification_show (titleBytes, bodyBytes, pathBytes) <> 0

    /// Thông tin hiển thị thô từ `CGDisplay` + `NSScreen` (hệ tọa độ Top-Left logical points).
    type NativeDisplayInfo =
        {
          DisplayId: uint32
          IsPrimary: bool
          X: float
          Y: float
          Width: float
          Height: float
          BackingScaleFactor: float
          SafeAreaTop: float
          VisibleX: float
          VisibleY: float
          VisibleWidth: float
          VisibleHeight: float
          Name: string
        }

    let private decodeNullTerminatedUtf8 (bytes: byte[]) : string =
        if isNull bytes || bytes.Length = 0 then
            ""
        else
            let mutable len = 0
            while len < bytes.Length && bytes.[len] <> 0uy do
                len <- len + 1
            if len = 0 then
                ""
            else
                System.Text.Encoding.UTF8.GetString(bytes, 0, len)

    /// Liệt kê tất cả màn hình active (không mirror) trực tiếp từ WindowServer (không cache tĩnh).
    let getDisplays () : NativeDisplayInfo list =
        let maxCount = 64
        let buffer = Array.zeroCreate<RawMacDisplayInfo> maxCount
        let count = fshot_macos_get_displays (buffer, maxCount)
        if count <= 0 then
            []
        else
            let clamped = min count buffer.Length
            [ for i in 0 .. clamped - 1 do
                  let r = buffer.[i]
                  yield
                      {
                        DisplayId = r.DisplayId
                        IsPrimary = r.IsPrimary <> 0
                        X = r.X
                        Y = r.Y
                        Width = r.Width
                        Height = r.Height
                        BackingScaleFactor =
                            if r.BackingScaleFactor > 0.0 then r.BackingScaleFactor else 1.0
                        SafeAreaTop = if r.SafeAreaTop > 0.0 then r.SafeAreaTop else 0.0
                        VisibleX = r.VisibleX
                        VisibleY = r.VisibleY
                        VisibleWidth = r.VisibleWidth
                        VisibleHeight = r.VisibleHeight
                        Name = decodeNullTerminatedUtf8 r.NameBytes
                      } ]

    /// Lấy tọa độ con trỏ chuột theo hệ Top-Left của `CGDisplayBounds`.
    let getCursorPosition () : (float * float) option =
        let mutable x = 0.0
        let mutable y = 0.0
        if fshot_macos_get_cursor_position (&x, &y) <> 0 then
            Some(x, y)
        else
            None

    /// Chuẩn hóa buffer BGRA8888 từ không gian màu nguồn (`0 = sRGB`, `1 = Display P3`)
    /// sang `sRGB` BGRA8888 (`premultipliedFirst | byteOrder32Little`).
    let convertBgraToSrgb
        (srcBgra: byte[])
        (width: int)
        (height: int)
        (srcStride: int)
        (srcColorSpace: int)
        (outBgra: byte[])
        : int option =
        if isNull srcBgra || isNull outBgra || width <= 0 || height <= 0 then
            None
        else
            let mutable outStride = 0
            let ok =
                fshot_macos_convert_bgra_to_srgb (
                    srcBgra,
                    width,
                    height,
                    srcStride,
                    srcColorSpace,
                    outBgra,
                    outBgra.Length,
                    &outStride
                )
            if ok <> 0 then Some outStride else None

    /// Mã kết quả trả về từ `fshot_macos_capture_display_sck`.
    [<Literal>]
    let CaptureOk = 0

    [<Literal>]
    let CaptureErrPermissionDenied = 1

    [<Literal>]
    let CaptureErrUserCancelled = 2

    [<Literal>]
    let CaptureErrScreenNotFound = 3

    [<Literal>]
    let CaptureErrSurfaceEmpty = 4

    [<Literal>]
    let CaptureErrApiUnavailable = 5

    [<Literal>]
    let CaptureErrBufferTooSmall = 6

    [<Literal>]
    let CaptureErrUnknown = 7

    /// Chụp một màn hình bằng `ScreenCaptureKit` (`SCScreenshotManager` 14+ / `SCStream` 12.3–13.x),
    /// chuẩn hóa về `sRGB` `BGRA8888`.
    let captureDisplaySck
        (displayId: uint32)
        (physicalWidth: int)
        (physicalHeight: int)
        (showsCursor: bool)
        (outBgra: byte[])
        : int * int * int * int =
        if isNull outBgra || outBgra.Length = 0 then
            (CaptureErrSurfaceEmpty, 0, 0, 0)
        else
            let mutable w = 0
            let mutable h = 0
            let mutable stride = 0
            let status =
                fshot_macos_capture_display_sck (
                    displayId,
                    physicalWidth,
                    physicalHeight,
                    (if showsCursor then 1 else 0),
                    outBgra,
                    outBgra.Length,
                    &w,
                    &h,
                    &stride
                )
            (status, w, h, stride)

    /// Fallback chụp một màn hình bằng `CGDisplayCreateImage` (macOS < 12.3 hoặc khi `ScreenCaptureKit` lỗi).
    let captureDisplayCg (displayId: uint32) (outBgra: byte[]) : int * int * int * int =
        if isNull outBgra || outBgra.Length = 0 then
            (CaptureErrSurfaceEmpty, 0, 0, 0)
        else
            let mutable w = 0
            let mutable h = 0
            let mutable stride = 0
            let status = fshot_macos_capture_display_cg (displayId, outBgra, outBgra.Length, &w, &h, &stride)
            (status, w, h, stride)

    /// Cấu hình `NSWindow` overlay (borderless, no shadow, `NSScreenSaverWindowLevel`,
    /// `CanJoinAllSpaces | FullScreenAuxiliary | Stationary | IgnoresCycle`) và đặt frame theo hệ Bottom-Left.
    let configureOverlayWindow
        (nsWindowHandle: nativeint)
        (bottomLeftX: float)
        (bottomLeftY: float)
        (width: float)
        (height: float)
        (makeKey: bool)
        : bool =
        if nsWindowHandle = 0n || width <= 0.0 || height <= 0.0 then
            false
        else
            fshot_macos_configure_overlay_window (
                nsWindowHandle,
                bottomLeftX,
                bottomLeftY,
                width,
                height,
                (if makeKey then 1 else 0)
            )
            <> 0

    /// Cài Carbon event handler cho signature `'FSHt'` (pin callback tránh GC).
    let hotkeyInstall (onTriggered: uint32 -> unit) : bool =
        let cb = HotkeyCallback(onTriggered)
        pinnedHotkeyCallback <- Some cb
        fshot_macos_hotkey_install cb <> 0

    /// Đăng ký một Carbon global hotkey; trả về `(OSStatus, EventHotKeyRef)`.
    let hotkeyRegister (hotkeyId: uint32) (carbonKeyCode: uint32) (carbonModifiers: uint32) : int * nativeint =
        let mutable hotKeyRef = 0n
        let status = fshot_macos_hotkey_register (hotkeyId, carbonKeyCode, carbonModifiers, &hotKeyRef)
        (status, hotKeyRef)

    /// Hủy đăng ký một Carbon `EventHotKeyRef`.
    let hotkeyUnregister (hotKeyRef: nativeint) : unit =
        if hotKeyRef <> 0n then
            fshot_macos_hotkey_unregister hotKeyRef

    /// Gỡ Carbon event handler và giải phóng callback.
    let hotkeyUninstall () : unit =
        fshot_macos_hotkey_uninstall ()
        pinnedHotkeyCallback <- None
