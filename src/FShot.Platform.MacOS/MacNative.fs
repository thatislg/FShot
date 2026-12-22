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
