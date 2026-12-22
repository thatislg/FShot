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

#ifdef __cplusplus
}
#endif

#endif // FSHOT_MACOS_SHIM_H
