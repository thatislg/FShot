namespace FShot.Platform.MacOS.Environment

open System.Runtime.InteropServices
open System.Threading

/// Kết quả kiểm tra quyền Screen Recording có cơ chế chống spam popup hệ thống.
type ScreenCapturePermissionStatus =
    | Granted
    | DeniedPromptRequested
    | DeniedAlreadyRequested

/// Bộ điều phối kiểm tra / yêu cầu quyền Screen Recording:
/// - **Không bao giờ** cache vĩnh viễn trạng thái `true` (đáp ứng prompt định kỳ macOS 15+).
/// - Chỉ gọi hàm request hệ thống (`CGRequestScreenCaptureAccess`) **tối đa 1 lần** trong vòng đời tiến trình.
type MacTccPermissionGate(preflight: unit -> bool, request: unit -> bool) =
    let mutable requestAttempted = 0

    /// Kiểm tra nhẹ lại quyền hiện hành từ OS (không cache).
    member _.HasPermission() : bool = preflight ()

    /// Đã từng gọi popup yêu cầu quyền hay chưa.
    member _.HasRequestedOnce: bool = Volatile.Read(&requestAttempted) = 1

    /// Kiểm tra quyền; nếu thiếu và chưa từng yêu cầu thì gọi `request` đúng 1 lần duy nhất.
    member _.CheckAndRequestOnce() : ScreenCapturePermissionStatus =
        if preflight () then
            ScreenCapturePermissionStatus.Granted
        elif Interlocked.CompareExchange(&requestAttempted, 1, 0) = 0 then
            if request () then
                ScreenCapturePermissionStatus.Granted
            else
                ScreenCapturePermissionStatus.DeniedPromptRequested
        else
            ScreenCapturePermissionStatus.DeniedAlreadyRequested

/// Hỗ trợ kiểm tra & yêu cầu quyền TCC trên macOS (Screen Recording & Accessibility).
/// Xem tài liệu 01_02_TccPermissionsAndEnvironment.md, mục 2.
module MacTccPermissionHelper =

    [<Literal>]
    let private CoreGraphicsLib = "/System/Library/Frameworks/CoreGraphics.framework/CoreGraphics"

    [<Literal>]
    let private ApplicationServicesLib = "/System/Library/Frameworks/ApplicationServices.framework/ApplicationServices"

    /// Deep link mở thẳng mục Screen Recording trong System Settings.
    [<Literal>]
    let ScreenRecordingSettingsUrl =
        "x-apple.systempreferences:com.apple.preference.security?Privacy_ScreenCapture"

    /// Deep link mở thẳng mục Accessibility trong System Settings.
    [<Literal>]
    let AccessibilitySettingsUrl =
        "x-apple.systempreferences:com.apple.preference.security?Privacy_Accessibility"

    [<DllImport(CoreGraphicsLib, CallingConvention = CallingConvention.Cdecl)>]
    extern byte private CGPreflightScreenCaptureAccess()

    [<DllImport(CoreGraphicsLib, CallingConvention = CallingConvention.Cdecl)>]
    extern byte private CGRequestScreenCaptureAccess()

    [<DllImport(ApplicationServicesLib, CallingConvention = CallingConvention.Cdecl)>]
    extern byte private AXIsProcessTrusted()

    /// Kiểm tra trực tiếp quyền Screen Recording từ macOS (không cache).
    let hasScreenRecordingPermission () : bool =
        CGPreflightScreenCaptureAccess () <> 0uy

    /// Gọi trực tiếp hộp thoại yêu cầu quyền Screen Recording của macOS.
    let private requestScreenRecordingPermissionRaw () : bool =
        CGRequestScreenCaptureAccess () <> 0uy

    /// Kiểm tra trực tiếp quyền Accessibility từ macOS (không cache).
    /// Carbon `RegisterEventHotKey` không cần quyền này; chỉ cần nếu bật `CGEventTap`.
    let hasAccessibilityPermission () : bool =
        AXIsProcessTrusted () <> 0uy

    let private defaultGate =
        MacTccPermissionGate(hasScreenRecordingPermission, requestScreenRecordingPermissionRaw)

    /// Kiểm tra quyền Screen Recording; nếu thiếu và chưa từng prompt thì gọi
    /// `CGRequestScreenCaptureAccess()` tối đa 1 lần trong vòng đời tiến trình.
    let ensureScreenRecordingPermissionOnce () : ScreenCapturePermissionStatus =
        defaultGate.CheckAndRequestOnce()

    /// Đã từng gọi `CGRequestScreenCaptureAccess()` trong phiên chạy hiện tại hay chưa.
    let hasRequestedScreenRecordingOnce () : bool =
        defaultGate.HasRequestedOnce

    /// Trả về deep link mở đúng trang cài đặt Screen Recording trên macOS.
    let getScreenRecordingSettingsUrl () : string =
        ScreenRecordingSettingsUrl

    /// Trả về deep link mở đúng trang cài đặt Accessibility trên macOS.
    let getAccessibilitySettingsUrl () : string =
        AccessibilitySettingsUrl
