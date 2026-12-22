#import <Foundation/Foundation.h>
#import <AppKit/AppKit.h>
#import <Carbon/Carbon.h>
#import <CoreGraphics/CoreGraphics.h>
#import <CoreMedia/CoreMedia.h>
#import <CoreVideo/CoreVideo.h>
#import <ScreenCaptureKit/ScreenCaptureKit.h>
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

static NSScreen* fshot_find_nsscreen_for_display(CGDirectDisplayID displayId, NSArray<NSScreen *> *screens) {
    if (screens == nil) {
        return nil;
    }
    for (NSScreen *screen in screens) {
        NSDictionary *desc = screen.deviceDescription;
        NSNumber *screenNumber = desc[@"NSScreenNumber"];
        if (screenNumber != nil && (CGDirectDisplayID)[screenNumber unsignedIntValue] == displayId) {
            return screen;
        }
    }
    return nil;
}

int32_t fshot_macos_get_displays(FShotMacDisplayInfo* outDisplays, int32_t maxCount) {
    if (outDisplays == NULL || maxCount <= 0) {
        return 0;
    }
    @autoreleasepool {
        enum { kMaxActive = 64 };
        CGDirectDisplayID activeIds[kMaxActive];
        uint32_t activeCount = 0;
        CGError err = CGGetActiveDisplayList(kMaxActive, activeIds, &activeCount);
        if (err != kCGErrorSuccess || activeCount == 0) {
            return 0;
        }

        CGDirectDisplayID filteredIds[kMaxActive];
        uint32_t filteredCount = 0;
        double primaryHeight = 0.0;
        BOOL foundPrimary = NO;

        for (uint32_t i = 0; i < activeCount; i++) {
            CGDirectDisplayID displayId = activeIds[i];
            if (CGDisplayMirrorsDisplay(displayId) != kCGNullDirectDisplay) {
                continue;
            }
            filteredIds[filteredCount++] = displayId;
            if (CGDisplayIsMain(displayId)) {
                CGRect bounds = CGDisplayBounds(displayId);
                primaryHeight = bounds.size.height;
                foundPrimary = YES;
            }
        }

        if (filteredCount == 0) {
            return 0;
        }

        if (!foundPrimary) {
            CGRect firstBounds = CGDisplayBounds(filteredIds[0]);
            primaryHeight = firstBounds.size.height;
        }

        NSArray<NSScreen *> *nsScreens = [NSScreen screens];
        int32_t writeLimit = (int32_t)filteredCount < maxCount ? (int32_t)filteredCount : maxCount;

        for (int32_t i = 0; i < writeLimit; i++) {
            CGDirectDisplayID displayId = filteredIds[i];
            CGRect bounds = CGDisplayBounds(displayId);

            FShotMacDisplayInfo info;
            memset(&info, 0, sizeof(info));
            info.displayId = (uint32_t)displayId;
            info.isPrimary = CGDisplayIsMain(displayId) ? 1 : 0;
            info.x = bounds.origin.x;
            info.y = bounds.origin.y;
            info.width = bounds.size.width;
            info.height = bounds.size.height;
            info.backingScaleFactor = 1.0;
            info.safeAreaTop = 0.0;
            info.visibleX = bounds.origin.x;
            info.visibleY = bounds.origin.y;
            info.visibleWidth = bounds.size.width;
            info.visibleHeight = bounds.size.height;

            NSScreen *matched = fshot_find_nsscreen_for_display(displayId, nsScreens);
            if (matched != nil) {
                double scale = (double)matched.backingScaleFactor;
                if (scale > 0.0) {
                    info.backingScaleFactor = scale;
                }
                if (@available(macOS 12.0, *)) {
                    info.safeAreaTop = (double)matched.safeAreaInsets.top;
                }
                NSRect vf = matched.visibleFrame;
                info.visibleX = vf.origin.x;
                info.visibleY = primaryHeight - (vf.origin.y + vf.size.height);
                info.visibleWidth = vf.size.width;
                info.visibleHeight = vf.size.height;

                NSString *localName = matched.localizedName;
                if (localName != nil && localName.length > 0) {
                    const char *utf8 = [localName UTF8String];
                    if (utf8 != NULL) {
                        strncpy(info.name, utf8, sizeof(info.name) - 1);
                        info.name[sizeof(info.name) - 1] = '\0';
                    }
                }
            }

            if (info.name[0] == '\0') {
                snprintf(info.name, sizeof(info.name), "Display %u", (unsigned int)displayId);
            }

            outDisplays[i] = info;
        }

        return writeLimit;
    }
}

int32_t fshot_macos_get_cursor_position(double* outX, double* outY) {
    if (outX == NULL || outY == NULL) {
        return 0;
    }
    CGEventRef event = CGEventCreate(NULL);
    if (event == NULL) {
        return 0;
    }
    CGPoint loc = CGEventGetLocation(event);
    CFRelease(event);
    *outX = (double)loc.x;
    *outY = (double)loc.y;
    return 1;
}

/// Internal helper (reused by ScreenCaptureKit and CGDisplayCreateImage in PM3.03/PM3.04):
/// Draws a CGImageRef into a tightly-packed sRGB BGRA8888 buffer
/// (kCGImageAlphaPremultipliedFirst | kCGBitmapByteOrder32Little).
static int32_t fshot_macos_cgimage_to_srgb_bgra(
    CGImageRef image,
    uint8_t* outBuffer,
    int32_t outCapacityBytes,
    int32_t* outWidth,
    int32_t* outHeight,
    int32_t* outStride) {
    if (image == NULL || outBuffer == NULL || outCapacityBytes <= 0) {
        return 0;
    }

    size_t w = CGImageGetWidth(image);
    size_t h = CGImageGetHeight(image);
    if (w == 0 || h == 0 || w > (size_t)INT32_MAX / 4 || h > (size_t)INT32_MAX) {
        return 0;
    }

    int64_t stride64 = (int64_t)w * 4;
    int64_t requiredBytes64 = stride64 * (int64_t)h;
    if (requiredBytes64 <= 0 || requiredBytes64 > (int64_t)outCapacityBytes) {
        return 0;
    }

    CGColorSpaceRef srgbSpace = CGColorSpaceCreateWithName(kCGColorSpaceSRGB);
    if (srgbSpace == NULL) {
        return 0;
    }

    CGBitmapInfo bitmapInfo = (CGBitmapInfo)kCGImageAlphaPremultipliedFirst | kCGBitmapByteOrder32Little;
    CGContextRef ctx = CGBitmapContextCreate(
        outBuffer,
        w,
        h,
        8,
        (size_t)stride64,
        srgbSpace,
        bitmapInfo);

    if (ctx == NULL) {
        CGColorSpaceRelease(srgbSpace);
        return 0;
    }

    CGContextSetBlendMode(ctx, kCGBlendModeCopy);
    CGContextDrawImage(ctx, CGRectMake(0.0, 0.0, (CGFloat)w, (CGFloat)h), image);
    CGContextFlush(ctx);

    CGContextRelease(ctx);
    CGColorSpaceRelease(srgbSpace);

    if (outWidth != NULL) *outWidth = (int32_t)w;
    if (outHeight != NULL) *outHeight = (int32_t)h;
    if (outStride != NULL) *outStride = (int32_t)stride64;
    return 1;
}

int32_t fshot_macos_convert_bgra_to_srgb(
    const uint8_t* srcBgra,
    int32_t width,
    int32_t height,
    int32_t srcStride,
    int32_t srcColorSpace,
    uint8_t* outBgra,
    int32_t outCapacityBytes,
    int32_t* outStride) {
    if (srcBgra == NULL || outBgra == NULL || width <= 0 || height <= 0) {
        return 0;
    }

    int64_t minSrcStride64 = (int64_t)width * 4;
    if ((int64_t)srcStride < minSrcStride64) {
        return 0;
    }

    int64_t srcBytes64 = (int64_t)srcStride * (int64_t)height;
    if (srcBytes64 <= 0 || srcBytes64 > (int64_t)INT32_MAX) {
        return 0;
    }

    CFStringRef csName = (srcColorSpace == FSHOT_COLOR_SPACE_DISPLAY_P3)
        ? kCGColorSpaceDisplayP3
        : kCGColorSpaceSRGB;

    CGColorSpaceRef sourceSpace = CGColorSpaceCreateWithName(csName);
    if (sourceSpace == NULL) {
        return 0;
    }

    CGDataProviderRef provider = CGDataProviderCreateWithData(
        NULL,
        srcBgra,
        (size_t)srcBytes64,
        NULL);
    if (provider == NULL) {
        CGColorSpaceRelease(sourceSpace);
        return 0;
    }

    CGBitmapInfo bitmapInfo = (CGBitmapInfo)kCGImageAlphaPremultipliedFirst | kCGBitmapByteOrder32Little;
    CGImageRef image = CGImageCreate(
        (size_t)width,
        (size_t)height,
        8,
        32,
        (size_t)srcStride,
        sourceSpace,
        bitmapInfo,
        provider,
        NULL,
        false,
        kCGRenderingIntentDefault);

    int32_t result = 0;
    if (image != NULL) {
        result = fshot_macos_cgimage_to_srgb_bgra(
            image,
            outBgra,
            outCapacityBytes,
            NULL,
            NULL,
            outStride);
        CGImageRelease(image);
    }

    CGDataProviderRelease(provider);
    CGColorSpaceRelease(sourceSpace);
    return result;
}

static int32_t fshot_map_sck_error(NSError *error) {
    if (error == nil) {
        return FSHOT_CAPTURE_ERR_UNKNOWN;
    }
    if (@available(macOS 12.3, *)) {
        if ([error.domain isEqualToString:SCStreamErrorDomain] &&
            error.code == SCStreamErrorUserDeclined) {
            return FSHOT_CAPTURE_ERR_USER_CANCELLED;
        }
    }
    return FSHOT_CAPTURE_ERR_UNKNOWN;
}

static int32_t fshot_write_cgimage_checked(
    CGImageRef image,
    uint8_t* outBgra,
    int32_t outCapacityBytes,
    int32_t* outWidth,
    int32_t* outHeight,
    int32_t* outStride) {
    if (image == NULL) {
        return FSHOT_CAPTURE_ERR_SURFACE_EMPTY;
    }
    size_t w = CGImageGetWidth(image);
    size_t h = CGImageGetHeight(image);
    if (w == 0 || h == 0) {
        return FSHOT_CAPTURE_ERR_SURFACE_EMPTY;
    }
    int64_t requiredStride = (int64_t)w * 4;
    int64_t requiredBytes = requiredStride * (int64_t)h;
    if (requiredBytes <= 0 || requiredBytes > (int64_t)outCapacityBytes) {
        if (outWidth != NULL) *outWidth = (int32_t)w;
        if (outHeight != NULL) *outHeight = (int32_t)h;
        if (outStride != NULL) *outStride = (int32_t)requiredStride;
        return FSHOT_CAPTURE_ERR_BUFFER_TOO_SMALL;
    }
    int32_t ok = fshot_macos_cgimage_to_srgb_bgra(
        image,
        outBgra,
        outCapacityBytes,
        outWidth,
        outHeight,
        outStride);
    return ok ? FSHOT_CAPTURE_OK : FSHOT_CAPTURE_ERR_UNKNOWN;
}

API_AVAILABLE(macos(12.3))
@interface FShotSingleFrameOutput : NSObject <SCStreamOutput, SCStreamDelegate>
@property (nonatomic, strong) dispatch_semaphore_t semaphore;
@property (nonatomic, assign) BOOL hasCaptured;
@property (nonatomic, assign) CGImageRef capturedImage;
@property (nonatomic, strong) NSError *captureError;
@end

@implementation FShotSingleFrameOutput

- (void)dealloc {
    if (_capturedImage != NULL) {
        CGImageRelease(_capturedImage);
        _capturedImage = NULL;
    }
}

- (void)stream:(SCStream *)stream
didOutputSampleBuffer:(CMSampleBufferRef)sampleBuffer
        ofType:(SCStreamOutputType)type {
    (void)stream;
    if (type != SCStreamOutputTypeScreen || sampleBuffer == NULL) {
        return;
    }
    @synchronized(self) {
        if (self.hasCaptured) {
            return;
        }
        CVImageBufferRef imageBuffer = CMSampleBufferGetImageBuffer(sampleBuffer);
        if (imageBuffer == NULL) {
            return;
        }
        CVReturn lockResult = CVPixelBufferLockBaseAddress(imageBuffer, kCVPixelBufferLock_ReadOnly);
        if (lockResult != kCVReturnSuccess) {
            return;
        }

        void *baseAddr = CVPixelBufferGetBaseAddress(imageBuffer);
        size_t width = CVPixelBufferGetWidth(imageBuffer);
        size_t height = CVPixelBufferGetHeight(imageBuffer);
        size_t bytesPerRow = CVPixelBufferGetBytesPerRow(imageBuffer);

        if (baseAddr != NULL && width > 0 && height > 0 && bytesPerRow >= width * 4) {
            size_t totalBytes = bytesPerRow * height;
            NSData *copiedData = [NSData dataWithBytes:baseAddr length:totalBytes];
            CGColorSpaceRef srcSpace = CVImageBufferGetColorSpace(imageBuffer);
            BOOL createdFallbackSpace = NO;
            if (srcSpace == NULL) {
                srcSpace = CGColorSpaceCreateWithName(kCGColorSpaceSRGB);
                createdFallbackSpace = (srcSpace != NULL);
            }
            if (copiedData != nil && srcSpace != NULL) {
                CGDataProviderRef provider = CGDataProviderCreateWithCFData((__bridge CFDataRef)copiedData);
                if (provider != NULL) {
                    CGBitmapInfo bitmapInfo = (CGBitmapInfo)kCGImageAlphaPremultipliedFirst | kCGBitmapByteOrder32Little;
                    CGImageRef cgImage = CGImageCreate(
                        width,
                        height,
                        8,
                        32,
                        bytesPerRow,
                        srcSpace,
                        bitmapInfo,
                        provider,
                        NULL,
                        false,
                        kCGRenderingIntentDefault);
                    CGDataProviderRelease(provider);
                    if (cgImage != NULL) {
                        self.capturedImage = cgImage;
                        self.hasCaptured = YES;
                        dispatch_semaphore_signal(self.semaphore);
                    }
                }
            }
            if (createdFallbackSpace && srcSpace != NULL) {
                CGColorSpaceRelease(srcSpace);
            }
        }

        CVPixelBufferUnlockBaseAddress(imageBuffer, kCVPixelBufferLock_ReadOnly);
    }
}

- (void)stream:(SCStream *)stream didStopWithError:(NSError *)error {
    (void)stream;
    @synchronized(self) {
        if (!self.hasCaptured && self.captureError == nil) {
            self.captureError = error;
            self.hasCaptured = YES;
            dispatch_semaphore_signal(self.semaphore);
        }
    }
}

@end

int32_t fshot_macos_capture_display_sck(
    uint32_t displayId,
    int32_t physicalWidth,
    int32_t physicalHeight,
    int32_t showsCursor,
    uint8_t* outBgra,
    int32_t outCapacityBytes,
    int32_t* outWidth,
    int32_t* outHeight,
    int32_t* outStride) {
    if (outBgra == NULL || outCapacityBytes <= 0 || physicalWidth <= 0 || physicalHeight <= 0) {
        return FSHOT_CAPTURE_ERR_SURFACE_EMPTY;
    }

    if (!CGPreflightScreenCaptureAccess()) {
        return FSHOT_CAPTURE_ERR_PERMISSION_DENIED;
    }

    if (@available(macOS 12.3, *)) {
        @autoreleasepool {
            dispatch_semaphore_t contentSem = dispatch_semaphore_create(0);
            __block SCShareableContent *shareableContent = nil;
            __block NSError *contentError = nil;

            [SCShareableContent getShareableContentExcludingDesktopWindows:NO
                                                       onScreenWindowsOnly:YES
                                                         completionHandler:^(SCShareableContent * _Nullable content, NSError * _Nullable error) {
                shareableContent = content;
                contentError = error;
                dispatch_semaphore_signal(contentSem);
            }];

            dispatch_time_t timeout = dispatch_time(DISPATCH_TIME_NOW, (int64_t)(5 * NSEC_PER_SEC));
            if (dispatch_semaphore_wait(contentSem, timeout) != 0) {
                return FSHOT_CAPTURE_ERR_UNKNOWN;
            }
            if (contentError != nil) {
                return fshot_map_sck_error(contentError);
            }
            if (shareableContent == nil) {
                return FSHOT_CAPTURE_ERR_SURFACE_EMPTY;
            }

            SCDisplay *targetDisplay = nil;
            for (SCDisplay *d in shareableContent.displays) {
                if (d.displayID == displayId) {
                    targetDisplay = d;
                    break;
                }
            }
            if (targetDisplay == nil) {
                return FSHOT_CAPTURE_ERR_SCREEN_NOT_FOUND;
            }

            pid_t currentPid = [NSRunningApplication currentApplication].processIdentifier;
            NSMutableArray<SCRunningApplication *> *excludedApps = [NSMutableArray array];
            for (SCRunningApplication *app in shareableContent.applications) {
                if (app.processID == currentPid) {
                    [excludedApps addObject:app];
                }
            }

            SCContentFilter *filter = [[SCContentFilter alloc] initWithDisplay:targetDisplay
                                                         excludingApplications:excludedApps
                                                              exceptingWindows:@[]];

            SCStreamConfiguration *config = [[SCStreamConfiguration alloc] init];
            config.width = (size_t)physicalWidth;
            config.height = (size_t)physicalHeight;
            config.pixelFormat = kCVPixelFormatType_32BGRA;
            config.showsCursor = (showsCursor != 0);
            config.queueDepth = 1;

            // macOS 14.0+ (Sonoma): SCScreenshotManager single-shot capture
            if (@available(macOS 14.0, *)) {
                dispatch_semaphore_t shotSem = dispatch_semaphore_create(0);
                __block CGImageRef shotImage = NULL;
                __block NSError *shotError = nil;

                [SCScreenshotManager captureImageWithFilter:filter
                                              configuration:config
                                          completionHandler:^(CGImageRef _Nullable sampleImage, NSError * _Nullable error) {
                    if (sampleImage != NULL) {
                        shotImage = (CGImageRef)CFRetain(sampleImage);
                    }
                    shotError = error;
                    dispatch_semaphore_signal(shotSem);
                }];

                dispatch_time_t shotTimeout = dispatch_time(DISPATCH_TIME_NOW, (int64_t)(5 * NSEC_PER_SEC));
                if (dispatch_semaphore_wait(shotSem, shotTimeout) != 0) {
                    return FSHOT_CAPTURE_ERR_UNKNOWN;
                }
                if (shotError != nil) {
                    if (shotImage != NULL) CGImageRelease(shotImage);
                    return fshot_map_sck_error(shotError);
                }
                int32_t rc = fshot_write_cgimage_checked(
                    shotImage,
                    outBgra,
                    outCapacityBytes,
                    outWidth,
                    outHeight,
                    outStride);
                if (shotImage != NULL) {
                    CGImageRelease(shotImage);
                }
                return rc;
            }

            // macOS 12.3 - 13.x (Monterey / Ventura): SCStream single-frame capture
            FShotSingleFrameOutput *output = [[FShotSingleFrameOutput alloc] init];
            output.semaphore = dispatch_semaphore_create(0);

            SCStream *stream = [[SCStream alloc] initWithFilter:filter
                                                  configuration:config
                                                       delegate:output];

            dispatch_queue_t sampleQueue = dispatch_queue_create("com.fshot.sck.singleframe", DISPATCH_QUEUE_SERIAL);
            NSError *addErr = nil;
            if (![stream addStreamOutput:output type:SCStreamOutputTypeScreen sampleHandlerQueue:sampleQueue error:&addErr]) {
                return fshot_map_sck_error(addErr);
            }

            dispatch_semaphore_t startSem = dispatch_semaphore_create(0);
            __block NSError *startError = nil;
            [stream startCaptureWithCompletionHandler:^(NSError * _Nullable error) {
                startError = error;
                dispatch_semaphore_signal(startSem);
            }];

            dispatch_time_t startTimeout = dispatch_time(DISPATCH_TIME_NOW, (int64_t)(5 * NSEC_PER_SEC));
            if (dispatch_semaphore_wait(startSem, startTimeout) != 0 || startError != nil) {
                return fshot_map_sck_error(startError);
            }

            dispatch_time_t frameTimeout = dispatch_time(DISPATCH_TIME_NOW, (int64_t)(5 * NSEC_PER_SEC));
            dispatch_semaphore_wait(output.semaphore, frameTimeout);

            dispatch_semaphore_t stopSem = dispatch_semaphore_create(0);
            [stream stopCaptureWithCompletionHandler:^(NSError * _Nullable error) {
                (void)error;
                dispatch_semaphore_signal(stopSem);
            }];
            dispatch_semaphore_wait(stopSem, dispatch_time(DISPATCH_TIME_NOW, (int64_t)(2 * NSEC_PER_SEC)));

            if (output.capturedImage == NULL) {
                if (output.captureError != nil) {
                    return fshot_map_sck_error(output.captureError);
                }
                return FSHOT_CAPTURE_ERR_SURFACE_EMPTY;
            }

            return fshot_write_cgimage_checked(
                output.capturedImage,
                outBgra,
                outCapacityBytes,
                outWidth,
                outHeight,
                outStride);
        }
    }

    return FSHOT_CAPTURE_ERR_API_UNAVAILABLE;
}

int32_t fshot_macos_capture_display_cg(
    uint32_t displayId,
    uint8_t* outBgra,
    int32_t outCapacityBytes,
    int32_t* outWidth,
    int32_t* outHeight,
    int32_t* outStride) {
    if (outBgra == NULL || outCapacityBytes <= 0) {
        return FSHOT_CAPTURE_ERR_SURFACE_EMPTY;
    }

    if (!CGPreflightScreenCaptureAccess()) {
        return FSHOT_CAPTURE_ERR_PERMISSION_DENIED;
    }

    @autoreleasepool {
#pragma clang diagnostic push
#pragma clang diagnostic ignored "-Wdeprecated-declarations"
        CGImageRef image = CGDisplayCreateImage((CGDirectDisplayID)displayId);
#pragma clang diagnostic pop
        if (image == NULL) {
            return FSHOT_CAPTURE_ERR_SURFACE_EMPTY;
        }
        int32_t rc = fshot_write_cgimage_checked(
            image,
            outBgra,
            outCapacityBytes,
            outWidth,
            outHeight,
            outStride);
        CGImageRelease(image);
        return rc;
    }
}

int32_t fshot_macos_configure_overlay_window(
    void* nsWindowHandle,
    double bottomLeftX,
    double bottomLeftY,
    double width,
    double height,
    int32_t makeKey) {
    if (nsWindowHandle == NULL || width <= 0.0 || height <= 0.0) {
        return 0;
    }

    __block int32_t ok = 0;
    void (^applyBlock)(void) = ^{
        @autoreleasepool {
            id obj = (__bridge id)nsWindowHandle;
            NSWindow *window = nil;
            if ([obj isKindOfClass:[NSWindow class]]) {
                window = (NSWindow *)obj;
            } else if ([obj isKindOfClass:[NSView class]]) {
                window = ((NSView *)obj).window;
            }
            if (window == nil) {
                return;
            }

            window.styleMask = NSWindowStyleMaskBorderless;
            window.hasShadow = NO;
            window.opaque = NO;
            window.level = NSScreenSaverWindowLevel;
            window.collectionBehavior =
                NSWindowCollectionBehaviorCanJoinAllSpaces |
                NSWindowCollectionBehaviorFullScreenAuxiliary |
                NSWindowCollectionBehaviorStationary |
                NSWindowCollectionBehaviorIgnoresCycle;

            NSRect targetFrame = NSMakeRect(bottomLeftX, bottomLeftY, width, height);
            [window setFrame:targetFrame display:YES];

            if (makeKey != 0) {
                if (@available(macOS 14.0, *)) {
                    [NSApp activate];
                } else {
#pragma clang diagnostic push
#pragma clang diagnostic ignored "-Wdeprecated-declarations"
                    [NSApp activateIgnoringOtherApps:YES];
#pragma clang diagnostic pop
                }
                [window makeKeyAndOrderFront:nil];
            } else {
                [window orderFrontRegardless];
            }

            ok = 1;
        }
    };

    if ([NSThread isMainThread]) {
        applyBlock();
    } else {
        dispatch_sync(dispatch_get_main_queue(), applyBlock);
    }

    return ok;
}

static const OSType kFShotHotkeySignature = 'FSHt';
static fshot_macos_hotkey_cb gHotkeyCb = NULL;
static EventHandlerRef gHotkeyHandlerRef = NULL;

static OSStatus fshot_carbon_hotkey_handler(
    EventHandlerCallRef nextHandler,
    EventRef event,
    void *userData) {
    (void)nextHandler;
    (void)userData;
    EventHotKeyID hotKeyId;
    OSStatus err = GetEventParameter(
        event,
        kEventParamDirectObject,
        typeEventHotKeyID,
        NULL,
        sizeof(hotKeyId),
        NULL,
        &hotKeyId);
    if (err == noErr && hotKeyId.signature == kFShotHotkeySignature && gHotkeyCb != NULL) {
        gHotkeyCb((uint32_t)hotKeyId.id);
    }
    return noErr;
}

int32_t fshot_macos_hotkey_install(fshot_macos_hotkey_cb onTriggered) {
    gHotkeyCb = onTriggered;
    if (gHotkeyHandlerRef != NULL) {
        return 1;
    }

    EventTypeSpec eventType;
    eventType.eventClass = kEventClassKeyboard;
    eventType.eventKind = kEventHotKeyPressed;

    OSStatus err = InstallEventHandler(
        GetApplicationEventTarget(),
        NewEventHandlerUPP(fshot_carbon_hotkey_handler),
        1,
        &eventType,
        NULL,
        &gHotkeyHandlerRef);

    return (err == noErr && gHotkeyHandlerRef != NULL) ? 1 : 0;
}

int32_t fshot_macos_hotkey_register(
    uint32_t hotkeyId,
    uint32_t carbonKeyCode,
    uint32_t carbonModifiers,
    void** outHotKeyRef) {
    if (outHotKeyRef == NULL) {
        return -50; // paramErr
    }
    *outHotKeyRef = NULL;

    EventHotKeyID id;
    id.signature = kFShotHotkeySignature;
    id.id = hotkeyId;

    EventHotKeyRef hotKeyRef = NULL;
    OSStatus err = RegisterEventHotKey(
        carbonKeyCode,
        carbonModifiers,
        id,
        GetApplicationEventTarget(),
        0,
        &hotKeyRef);

    if (err == noErr && hotKeyRef != NULL) {
        *outHotKeyRef = (void*)hotKeyRef;
    }
    return (int32_t)err;
}

void fshot_macos_hotkey_unregister(void* hotKeyRef) {
    if (hotKeyRef != NULL) {
        UnregisterEventHotKey((EventHotKeyRef)hotKeyRef);
    }
}

void fshot_macos_hotkey_uninstall(void) {
    if (gHotkeyHandlerRef != NULL) {
        RemoveEventHandler(gHotkeyHandlerRef);
        gHotkeyHandlerRef = NULL;
    }
    gHotkeyCb = NULL;
}
