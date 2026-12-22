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

#ifdef __cplusplus
}
#endif

#endif // FSHOT_MACOS_SHIM_H
