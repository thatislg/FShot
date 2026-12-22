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

#ifdef __cplusplus
}
#endif

#endif // FSHOT_MACOS_SHIM_H
