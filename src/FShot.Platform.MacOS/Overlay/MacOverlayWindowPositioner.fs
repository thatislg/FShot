namespace FShot.Platform.MacOS.Overlay

open System
open FShot.Core.Geometry
open FShot.Platform.Abstractions.Platform
open FShot.Platform.MacOS
open FShot.Platform.MacOS.Screen

/// Các hàm hỗ trợ thuần cho định vị cửa sổ overlay trên macOS.
module MacOverlayWindowHelpers =

    /// Kiểm tra handle descriptor từ `Window.TryGetPlatformHandle()` có phải `NSWindow` hoặc `NSView` hay không.
    let isSupportedHandleDescriptor (descriptor: string) : bool =
        if String.IsNullOrWhiteSpace descriptor then
            false
        else
            String.Equals(descriptor, "NSWindow", StringComparison.OrdinalIgnoreCase)
            || String.Equals(descriptor, "NSView", StringComparison.OrdinalIgnoreCase)

    /// Quy đổi bounds logical từ hệ Top-Left (CoreGraphics / Avalonia) sang Bottom-Left (AppKit)
    /// dựa trên `primaryHeight` của màn hình chính.
    let computeOverlayFrame (primaryHeight: float) (logicalBounds: Rect) : Rect =
        MacCoordinateConversion.rectTopLeftToBottomLeft primaryHeight logicalBounds

    /// Kiểm tra xem con trỏ chuột (hệ Top-Left) có nằm trong `logicalBounds` hay không
    /// để chỉ kích hoạt focus (`makeKey`) cho cửa sổ overlay dưới con trỏ chuột.
    let shouldMakeKey (cursorPos: (float * float) option) (logicalBounds: Rect) : bool =
        match cursorPos with
        | Some(cx, cy) ->
            cx >= logicalBounds.Left
            && cx < logicalBounds.Right
            && cy >= logicalBounds.Top
            && cy < logicalBounds.Bottom
        | None -> true

/// Định vị cửa sổ overlay macOS (`NSWindow`) qua native shim:
/// - `level = NSScreenSaverWindowLevel` (cao hơn menu bar, Dock & Control Center).
/// - `collectionBehavior = CanJoinAllSpaces | FullScreenAuxiliary | Stationary | IgnoresCycle`.
/// - Borderless, no shadow, phủ kín toàn bộ `screen.frame` (quy đổi Top-Left → Bottom-Left theo `PrimaryHeight`).
/// - Nhận handle trực tiếp từ `Window.TryGetPlatformHandle()` (không dùng reflection).
/// Xem tài liệu 02_03_OverlaySpacesAndNotch.md, mục 2.
type MacOverlayWindowPositioner
    (
        screens: MacScreenEnumerator,
        ?applyNative: nativeint -> float -> float -> float -> float -> bool -> bool,
        ?getCursorPosition: unit -> (float * float) option
    ) =

    let runApply =
        defaultArg applyNative MacNative.configureOverlayWindow

    // Giữ tham số getCursorPosition để tương thích chữ ký constructor.
    let _readCursor =
        defaultArg getCursorPosition MacNative.getCursorPosition

    interface IOverlayWindowPositioner with
        member _.ApplyVirtualBounds(handle, handleDescriptor, logicalBounds, _physicalBounds) =
            if
                handle <> 0n
                && MacOverlayWindowHelpers.isSupportedHandleDescriptor handleDescriptor
                && logicalBounds.Width > 0.0
                && logicalBounds.Height > 0.0
            then
                let primaryHeight =
                    match screens.TryGetPrimaryHeight() with
                    | Some h when h > 0.0 -> h
                    | _ -> logicalBounds.Height

                let frame = MacOverlayWindowHelpers.computeOverlayFrame primaryHeight logicalBounds
                // Overlay đơn màn hình đích luôn nhận keyboard focus (`makeKey = true`),
                // kể cả khi chuột đang ở màn hình khác lúc người dùng chọn từ ScreenPickerWindow.
                runApply handle frame.X frame.Y frame.Width frame.Height true |> ignore
