#import <Foundation/Foundation.h>
#import <AppKit/AppKit.h>
#import <CoreGraphics/CoreGraphics.h>
#import <ServiceManagement/ServiceManagement.h>
#import <UserNotifications/UserNotifications.h>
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

int32_t fshot_macos_smapp_status(void) {
    if (@available(macOS 13.0, *)) {
        SMAppServiceStatus status = [SMAppService mainAppService].status;
        switch (status) {
            case SMAppServiceStatusEnabled:
                return 1;
            case SMAppServiceStatusRequiresApproval:
                return 2;
            case SMAppServiceStatusNotRegistered:
            case SMAppServiceStatusNotFound:
            default:
                return 0;
        }
    }
    return -1;
}

int32_t fshot_macos_smapp_register(void) {
    if (@available(macOS 13.0, *)) {
        @autoreleasepool {
            SMAppService *service = [SMAppService mainAppService];
            NSError *error = nil;
            BOOL ok = [service registerAndReturnError:&error];
            if (ok) {
                if (service.status == SMAppServiceStatusRequiresApproval) {
                    return 2;
                }
                return 0;
            }
            if (service.status == SMAppServiceStatusRequiresApproval) {
                return 2;
            }
            return -2;
        }
    }
    return -1;
}

int32_t fshot_macos_smapp_unregister(void) {
    if (@available(macOS 13.0, *)) {
        @autoreleasepool {
            SMAppService *service = [SMAppService mainAppService];
            NSError *error = nil;
            BOOL ok = [service unregisterAndReturnError:&error];
            return ok ? 0 : -2;
        }
    }
    return -1;
}

int32_t fshot_macos_clipboard_set_png(const uint8_t* bytes, int32_t length) {
    if (bytes == NULL || length <= 0) {
        return 0;
    }
    @autoreleasepool {
        NSPasteboard *pasteboard = [NSPasteboard generalPasteboard];
        if (pasteboard == nil) {
            return 0;
        }
        NSData *data = [NSData dataWithBytes:bytes length:(NSUInteger)length];
        if (data == nil) {
            return 0;
        }
        [pasteboard clearContents];
        BOOL ok = [pasteboard setData:data forType:NSPasteboardTypePNG];
        return ok ? 1 : 0;
    }
}

int32_t fshot_macos_clipboard_set_text(const char* utf8Text) {
    if (utf8Text == NULL) {
        return 0;
    }
    @autoreleasepool {
        NSPasteboard *pasteboard = [NSPasteboard generalPasteboard];
        if (pasteboard == nil) {
            return 0;
        }
        NSString *text = [NSString stringWithUTF8String:utf8Text];
        if (text == nil) {
            return 0;
        }
        [pasteboard clearContents];
        BOOL ok = [pasteboard setString:text forType:NSPasteboardTypeString];
        return ok ? 1 : 0;
    }
}

static fshot_macos_notification_click_cb gNotificationClickCb = NULL;

@interface FShotNotificationDelegate : NSObject <UNUserNotificationCenterDelegate>
@end

@implementation FShotNotificationDelegate

- (void)userNotificationCenter:(UNUserNotificationCenter *)center
       willPresentNotification:(UNNotification *)notification
         withCompletionHandler:(void (^)(UNNotificationPresentationOptions options))completionHandler {
    completionHandler(UNNotificationPresentationOptionBanner | UNNotificationPresentationOptionList | UNNotificationPresentationOptionSound);
}

- (void)userNotificationCenter:(UNUserNotificationCenter *)center
didReceiveNotificationResponse:(UNNotificationResponse *)response
         withCompletionHandler:(void (^)(void))completionHandler {
    NSDictionary *userInfo = response.notification.request.content.userInfo;
    id savedPath = userInfo[@"savedFilePath"];
    if ([savedPath isKindOfClass:[NSString class]] && gNotificationClickCb != NULL) {
        const char *utf8 = [(NSString *)savedPath UTF8String];
        if (utf8 != NULL && utf8[0] != '\0') {
            gNotificationClickCb(utf8);
        }
    }
    completionHandler();
}

@end

static FShotNotificationDelegate *gNotificationDelegate = nil;

static BOOL fshot_is_valid_app_bundle(void) {
    NSBundle *mainBundle = [NSBundle mainBundle];
    if (mainBundle == nil) {
        return NO;
    }
    NSString *bundleId = mainBundle.bundleIdentifier;
    NSString *bundlePath = mainBundle.bundlePath;
    if (bundleId == nil || bundleId.length == 0 || bundlePath == nil) {
        return NO;
    }
    return [[bundlePath lowercaseString] hasSuffix:@".app"];
}

int32_t fshot_macos_notification_init(fshot_macos_notification_click_cb onClick) {
    @autoreleasepool {
        if (!fshot_is_valid_app_bundle()) {
            return 0;
        }
        gNotificationClickCb = onClick;
        UNUserNotificationCenter *center = [UNUserNotificationCenter currentNotificationCenter];
        if (gNotificationDelegate == nil) {
            gNotificationDelegate = [[FShotNotificationDelegate alloc] init];
        }
        center.delegate = gNotificationDelegate;
        [center requestAuthorizationWithOptions:(UNAuthorizationOptionAlert | UNAuthorizationOptionSound)
                              completionHandler:^(BOOL granted, NSError * _Nullable error) {
                                  (void)granted;
                                  (void)error;
                              }];
        return 1;
    }
}

int32_t fshot_macos_notification_show(
    const char* titleUtf8,
    const char* bodyUtf8,
    const char* savedFilePathUtf8) {
    @autoreleasepool {
        if (!fshot_is_valid_app_bundle()) {
            return 0;
        }
        UNMutableNotificationContent *content = [[UNMutableNotificationContent alloc] init];
        content.title = titleUtf8 != NULL ? [NSString stringWithUTF8String:titleUtf8] : @"";
        content.body = bodyUtf8 != NULL ? [NSString stringWithUTF8String:bodyUtf8] : @"";
        content.sound = [UNNotificationSound defaultSound];

        if (savedFilePathUtf8 != NULL && savedFilePathUtf8[0] != '\0') {
            NSString *path = [NSString stringWithUTF8String:savedFilePathUtf8];
            if (path != nil) {
                content.userInfo = @{ @"savedFilePath": path };
            }
        }

        NSString *identifier = [[NSUUID UUID] UUIDString];
        UNNotificationRequest *request = [UNNotificationRequest requestWithIdentifier:identifier
                                                                              content:content
                                                                              trigger:nil];
        UNUserNotificationCenter *center = [UNUserNotificationCenter currentNotificationCenter];
        [center addNotificationRequest:request withCompletionHandler:^(NSError * _Nullable error) {
            (void)error;
        }];
        return 1;
    }
}
