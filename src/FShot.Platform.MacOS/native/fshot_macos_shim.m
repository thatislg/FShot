#import <Foundation/Foundation.h>
#include "fshot_macos_shim.h"

static const int32_t kFShotMacOSShimAbiVersion = 1;
static const char* kFShotMacOSShimVersionString = "1.0.0";

int32_t fshot_macos_shim_version(void) {
    return kFShotMacOSShimAbiVersion;
}

const char* fshot_macos_shim_version_string(void) {
    return kFShotMacOSShimVersionString;
}
