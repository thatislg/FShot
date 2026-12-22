#ifndef FSHOT_MACOS_SHIM_H
#define FSHOT_MACOS_SHIM_H

#include <stdint.h>

#ifdef __cplusplus
extern "C" {
#endif

/// Returns the C ABI version of libfshot_macos.dylib.
int32_t fshot_macos_shim_version(void);

/// Returns a static UTF-8 semantic version string for libfshot_macos.dylib.
const char* fshot_macos_shim_version_string(void);

/// Returns 1 if macOS "Displays have separate Spaces" is enabled (default),
/// or 0 if "spans-displays" is explicitly enabled in com.apple.spaces.
int32_t fshot_macos_has_separate_spaces(void);

/// Returns 1 if the current process is attached to a GUI WindowServer session,
/// or 0 when running headless (e.g. non-GUI SSH session).
int32_t fshot_macos_has_gui_session(void);

/// Returns SMAppService.mainApp status (macOS 13+):
/// 0 = not registered / not found, 1 = enabled, 2 = requiresApproval, -1 = unsupported.
int32_t fshot_macos_smapp_status(void);

/// Calls SMAppService.mainApp.register (macOS 13+):
/// 0 = success, 2 = requiresApproval, -1 = unsupported, -2 = error.
int32_t fshot_macos_smapp_register(void);

/// Calls SMAppService.mainApp.unregister (macOS 13+):
/// 0 = success, -1 = unsupported, -2 = error.
int32_t fshot_macos_smapp_unregister(void);

/// Replaces NSPasteboard.generalPasteboard contents with raw PNG bytes (public.png).
/// Returns 1 on success, 0 on failure.
int32_t fshot_macos_clipboard_set_png(const uint8_t* bytes, int32_t length);

/// Replaces NSPasteboard.generalPasteboard contents with a UTF-8 string (public.utf8-plain-text).
/// Returns 1 on success, 0 on failure.
int32_t fshot_macos_clipboard_set_text(const char* utf8Text);

/// Callback invoked when the user clicks a native macOS notification containing savedFilePath.
typedef void (*fshot_macos_notification_click_cb)(const char* savedFilePathUtf8);

/// Initializes UNUserNotificationCenter delegate (only when running inside a valid .app bundle).
/// Returns 1 if initialized, 0 if not in a valid .app bundle.
int32_t fshot_macos_notification_init(fshot_macos_notification_click_cb onClick);

/// Posts a native notification via UNUserNotificationCenter with optional savedFilePath userInfo.
/// Returns 1 if enqueued, 0 if unavailable / not authorized.
int32_t fshot_macos_notification_show(
    const char* titleUtf8,
    const char* bodyUtf8,
    const char* savedFilePathUtf8);

/// Snapshot of an active non-mirrored macOS display in CoreGraphics Top-Left logical points.
typedef struct {
    uint32_t displayId;
    int32_t isPrimary;
    double x;
    double y;
    double width;
    double height;
    double backingScaleFactor;
    double safeAreaTop;
    double visibleX;
    double visibleY;
    double visibleWidth;
    double visibleHeight;
    char name[128];
} FShotMacDisplayInfo;

/// Enumerates active, non-mirrored displays using CGGetActiveDisplayList + CGDisplayBounds
/// enriched with NSScreen metadata (scale, localizedName, safeAreaInsets.top, visibleFrame).
/// All returned coordinates use CoreGraphics Top-Left logical points.
/// Returns the number of displays written (up to maxCount), or 0 on error.
int32_t fshot_macos_get_displays(FShotMacDisplayInfo* outDisplays, int32_t maxCount);

/// Reads the current cursor location in CoreGraphics Top-Left logical points.
/// Returns 1 on success, 0 on failure.
int32_t fshot_macos_get_cursor_position(double* outX, double* outY);

/// Source color space selector for fshot_macos_convert_bgra_to_srgb.
/// 0 = kCGColorSpaceSRGB, 1 = kCGColorSpaceDisplayP3.
enum {
    FSHOT_COLOR_SPACE_SRGB = 0,
    FSHOT_COLOR_SPACE_DISPLAY_P3 = 1
};

/// Normalizes a BGRA8888 pixel buffer from srcColorSpace into a tightly-packed
/// sRGB BGRA8888 buffer (premultipliedFirst | byteOrder32Little).
/// Returns 1 on success, 0 on failure.
int32_t fshot_macos_convert_bgra_to_srgb(
    const uint8_t* srcBgra,
    int32_t width,
    int32_t height,
    int32_t srcStride,
    int32_t srcColorSpace,
    uint8_t* outBgra,
    int32_t outCapacityBytes,
    int32_t* outStride);

/// Capture status codes returned by fshot_macos_capture_display_sck.
enum {
    FSHOT_CAPTURE_OK = 0,
    FSHOT_CAPTURE_ERR_PERMISSION_DENIED = 1,
    FSHOT_CAPTURE_ERR_USER_CANCELLED = 2,
    FSHOT_CAPTURE_ERR_SCREEN_NOT_FOUND = 3,
    FSHOT_CAPTURE_ERR_SURFACE_EMPTY = 4,
    FSHOT_CAPTURE_ERR_API_UNAVAILABLE = 5,
    FSHOT_CAPTURE_ERR_BUFFER_TOO_SMALL = 6,
    FSHOT_CAPTURE_ERR_UNKNOWN = 7
};

/// Captures a single display via ScreenCaptureKit (SCScreenshotManager on macOS 14+,
/// SCStream single-frame on macOS 12.3-13.x), excluding the current application,
/// normalized to tightly-packed sRGB BGRA8888.
int32_t fshot_macos_capture_display_sck(
    uint32_t displayId,
    int32_t physicalWidth,
    int32_t physicalHeight,
    int32_t showsCursor,
    uint8_t* outBgra,
    int32_t outCapacityBytes,
    int32_t* outWidth,
    int32_t* outHeight,
    int32_t* outStride);

/// Fallback capture via CGDisplayCreateImage (for macOS < 12.3 or when SCK fails to initialize).
/// Still checks CGPreflightScreenCaptureAccess() first so missing permission returns
/// FSHOT_CAPTURE_ERR_PERMISSION_DENIED instead of a blank wallpaper image.
int32_t fshot_macos_capture_display_cg(
    uint32_t displayId,
    uint8_t* outBgra,
    int32_t outCapacityBytes,
    int32_t* outWidth,
    int32_t* outHeight,
    int32_t* outStride);

/// Configures an NSWindow (or NSView's owning NSWindow) handle as a borderless,
/// shadowless overlay at NSScreenSaverWindowLevel with
/// CanJoinAllSpaces | FullScreenAuxiliary | Stationary | IgnoresCycle,
/// and applies its frame in AppKit Bottom-Left coordinates.
/// Returns 1 on success, 0 if handle is NULL or invalid.
int32_t fshot_macos_configure_overlay_window(
    void* nsWindowHandle,
    double bottomLeftX,
    double bottomLeftY,
    double width,
    double height,
    int32_t makeKey);

/// Callback invoked when a registered Carbon global hotkey is triggered.
typedef void (*fshot_macos_hotkey_cb)(uint32_t hotkeyId);

/// Installs the Carbon event handler for hotkey signature 'FSHt'.
/// Returns 1 on success, 0 on failure.
int32_t fshot_macos_hotkey_install(fshot_macos_hotkey_cb onTriggered);

/// Registers a Carbon global hotkey with signature 'FSHt'.
/// Returns OSStatus (0 == noErr on success).
int32_t fshot_macos_hotkey_register(
    uint32_t hotkeyId,
    uint32_t carbonKeyCode,
    uint32_t carbonModifiers,
    void** outHotKeyRef);

/// Unregisters a previously registered Carbon EventHotKeyRef.
void fshot_macos_hotkey_unregister(void* hotKeyRef);

/// Removes the Carbon event handler and clears the callback.
void fshot_macos_hotkey_uninstall(void);

#ifdef __cplusplus
}
#endif

#endif // FSHOT_MACOS_SHIM_H
