#import <Foundation/Foundation.h>
#import <CoreGraphics/CoreGraphics.h>
#include "fshot_macos_shim.h"

static const int32_t kFShotMacOSShimAbiVersion = 1;
static const char* kFShotMacOSShimVersionString = "1.0.0";

int32_t fshot_macos_shim_version(void) {
    return kFShotMacOSShimAbiVersion;
}

const char* fshot_macos_shim_version_string(void) {
    return kFShotMacOSShimVersionString;
}

int32_t fshot_macos_has_separate_spaces(void) {
    @autoreleasepool {
        NSUserDefaults *defaults = [NSUserDefaults standardUserDefaults];
        NSDictionary *spaces = [defaults persistentDomainForName:@"com.apple.spaces"];
        if (spaces == nil) {
            return 1;
        }
        id spansValue = [spaces objectForKey:@"spans-displays"];
        if ([spansValue isKindOfClass:[NSNumber class]]) {
            return [(NSNumber *)spansValue boolValue] ? 0 : 1;
        }
        return 1;
    }
}

int32_t fshot_macos_has_gui_session(void) {
    CFDictionaryRef session = CGSessionCopyCurrentDictionary();
    if (session == NULL) {
        return 0;
    }
    CFIndex count = CFDictionaryGetCount(session);
    CFRelease(session);
    return count > 0 ? 1 : 0;
}
