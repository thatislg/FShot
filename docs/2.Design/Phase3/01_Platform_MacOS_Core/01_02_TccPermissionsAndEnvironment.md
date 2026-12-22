# TccPermissionsAndEnvironment — Nhận diện Môi trường & Quản lý Quyền TCC trên macOS

> Tài liệu này thiết kế `MacEnvironmentDetector` và `MacTccPermissionHelper` trong `FShot.Platform.MacOS`, giải quyết cơ chế kiểm soát quyền riêng tư TCC (Transparency, Consent, and Control) đặc thù của macOS.

---

## 1. Bộ Nhận diện Môi trường (`MacEnvironmentDetector`)

Ngay khi Composition Root (`Program.fs`) khởi tạo trên nhánh `MACOS`, `MacEnvironmentDetector` thu thập bản chụp bất biến `MacEnvironmentInfo`:

| Thuộc tính | Nguồn đọc | Mục đích sử dụng |
| :--- | :--- | :--- |
| `MacOsVersion` | `Environment.OSVersion.Version` (hoặc `sysctlbyname("kern.osproductversion")`) | Phân nhánh `SCScreenshotManager` (macOS 14+), `SCStream` single-frame (12.3–13.x), `SMAppService` (13+), fallback cũ hơn. |
| `Architecture` | `RuntimeInformation.OSArchitecture` (`Arm64` / `X64`) | Ghi log chẩn đoán, chọn native shim / xác định Rosetta 2 nếu cần. |
| `IsAppBundle` | Kiểm tra đường dẫn thực thi có nằm trong `*.app/Contents/MacOS/` hay không | Quyết định bật `SMAppService`, `UNUserNotificationCenter`, hay dùng fallback (`LaunchAgents`, `NotificationWindow`). |
| `IsSandboxed` | Kiểm tra biến môi trường `APP_SANDBOX_CONTAINER_ID` hoặc entitlement container | Xác định `IPackageInfo.IsSandboxed` và hành vi đường dẫn lưu trữ. |
| `HasSeparateSpaces` | Đọc `NSUserDefaults` domain `com.apple.spaces` khóa `spans-displays` (`false` = separate Spaces bật, đây là mặc định của macOS) | Quyết định chiến lược overlay (Per-Monitor Fullscreen vs Single Surface). |
| `DisplayServer` | Cố định `DisplayServerKind.Quartz` | Trừ khi chạy headless SSH không có GUI session (`CGSessionCopyCurrentDictionary` rỗng → `Headless`). |

### Ánh xạ sang `PlatformCapabilities` (giữ nguyên hợp đồng `Abstractions`)
- `Os`: `OsKind.MacOS`
- `DisplayServer`: `DisplayServerKind.Quartz` (hoặc `Headless` nếu không có WindowServer session)
- `SupportsProgrammaticGlobalHotkeys`: `true` (khi dùng Carbon `RegisterEventHotKey`)
- `SupportsVirtualDesktopOverlay`: `false` khi `HasSeparateSpaces = true` (mặc định macOS → dùng Per-Monitor Fullscreen Coordinator tương tự mô hình Wayland đã thiết kế); chỉ bật `true` nếu người dùng tắt *Displays have separate Spaces* và các màn hình có cùng DPI.
- `SupportsSystemTray`: `true` (`NSStatusBar` luôn hiện diện trên macOS menu bar, trừ khi người dùng bật ẩn tray icon trong config).
- `RequiresExternalShortcutSetupHint`: `false` mặc định (chỉ đặt `true` nếu người dùng chọn backend `CGEventTap` nhưng chưa cấp quyền Accessibility).

---

## 2. Thiết kế Quản lý Quyền TCC (`MacTccPermissionHelper`)

### 2.1 Ma trận Các Quyền macOS Liên quan đến F-Shot

| Quyền TCC | API Kiểm tra | API Yêu cầu | Có cần Restart App sau khi cấp? | Ảnh hưởng nếu Từ chối |
| :--- | :--- | :--- | :--- | :--- |
| **Screen Recording** | `CGPreflightScreenCaptureAccess()` | `CGRequestScreenCaptureAccess()` | **Có** (hầu hết phiên bản macOS chỉ áp dụng quyền mới sau khi relaunch tiến trình) | Không chụp được nội dung cửa sổ app khác (chỉ thấy wallpaper / menu bar). `ICaptureService` trả `Error CaptureError.PermissionDenied`. |
| **Accessibility** | `AXIsProcessTrusted()` | `AXIsProcessTrustedWithOptions` | Thường không (có hiệu lực ngay hoặc sau vài giây) | Chỉ ảnh hưởng nếu bật chế độ nâng cao `CGEventTap`. Carbon `RegisterEventHotKey` **không cần** quyền này. |
| **Notifications** | `UNUserNotificationCenter.getNotificationSettings` | `requestAuthorization(alert, sound)` | Không | Hệ thống không hiện banner native; F-Shot tự động fallback sang `NotificationWindow` của Avalonia. |

### 2.2 Nguyên tắc Trải nghiệm Người dùng (UX) Khi Thiếu Quyền Screen Recording
1. **Kiểm tra chủ động trước khi chụp (không để chụp ra ảnh wallpaper rỗng):**
   - Trong `MacCaptureService`, gọi `CGPreflightScreenCaptureAccess()` trước khi gọi `ScreenCaptureKit`.
   - Nếu trả `false`: **không** gọi API chụp (tránh hệ thống hiện popup chồng chéo hoặc trả về khung hình trống). Trả ngay `Error CaptureError.PermissionDenied`.
2. **Không spam popup hệ thống:**
   - Chỉ gọi `CGRequestScreenCaptureAccess()` **tối đa 1 lần** khi người dùng chủ động kích hoạt chụp lần đầu (hoặc bấm nút "Cấp quyền" trong UI hướng dẫn).
   - Ở các lần sau nếu vẫn thiếu quyền, hiển thị thông báo rõ ràng kèm đường dẫn sâu (deep link) mở đúng trang cài đặt macOS: `x-apple.systempreferences:com.apple.preference.security?Privacy_ScreenCapture`.
3. **Nút Khởi động lại (Relaunch) rõ ràng:**
   - Do macOS giữ trạng thái TCC Screen Recording theo vòng đời tiến trình, sau khi hướng dẫn người dùng bật công tắc trong System Settings, cần cung cấp thao tác **Khởi động lại F-Shot** để quyền có hiệu lực ngay.
4. **Cảnh báo đặc biệt khi phát triển (Ad-hoc Signing):**
   - Trên macOS, quyền TCC gắn với **code signature / cdhash** của binary. Nếu binary ad-hoc bị build lại, macOS coi đó là app mới và thu hồi quyền Screen Recording. Do đó trong quá trình dev/release cần ký ổn định bằng cùng một certificate (hoặc self-signed cert cố định nội bộ khi dev).

### 2.3 Xử lý Hết hạn / Thay đổi Quyền định kỳ trên macOS 15+ (Sequoia)
- Từ macOS 15 (Sequoia), hệ điều hành định kỳ nhắc người dùng xác nhận lại quyền Screen Recording (theo tháng hoặc tuần) đối với ứng dụng dùng API chụp nền.
- **Hướng xử lý:** không cache vĩnh viễn kết quả `hasScreenRecordingPermission = true` trong bộ nhớ suốt vòng đời daemon; luôn kiểm tra nhẹ lại bằng `CGPreflightScreenCaptureAccess()` tại thời điểm bắt đầu mỗi phiên chụp.
- Khi người dùng bấm **Không cho phép / Deny** trên hộp thoại định kỳ, ánh xạ sạch sẽ về `CaptureError.PermissionDenied` hoặc `CaptureError.UserCancelled` để hủy phiên chụp êm ái.
