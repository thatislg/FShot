# F-Shot macOS Progress — Sub-Phase 2: macOS Core Services

- **Trạng thái:** NOT STARTED (0 / 9 tasks)
- **File tổng quan:** [03_00_MacOS_Progress_Overview.md](file:///Users/lmo1720/Self-App/FShot/docs/3.Progress/phaseMacOS/03_00_MacOS_Progress_Overview.md)
- **Phạm vi tuyệt đối:** Chỉ tạo/sửa file trong `src/FShot.Platform.MacOS/` và `tests/FShot.Platform.MacOS.Tests/`.
- **Mục tiêu nghiệm thu Sub-Phase 2:** Hoàn chỉnh toàn bộ 9 dịch vụ hệ thống nền của macOS và nối vào `MacPlatformServicesFactory`, có unit test riêng cho từng module.

> **Lưu ý:** Mỗi task = **1 service nhỏ gọn = 1 session**.

---

## Checklist Chi tiết (1 Task = 1 Session)

### `PM2.01` — `MacEnvironmentDetector` & `PlatformCapabilities`
- **Thiết kế liên kết:**
  - [01_02_TccPermissionsAndEnvironment.md](file:///Users/lmo1720/Self-App/FShot/docs/2.Design/Phase3/01_Platform_MacOS_Core/01_02_TccPermissionsAndEnvironment.md) (mục 1)
- **Checklist:**
  - [ ] Thu thập `MacOsVersion`, `Architecture`, `IsAppBundle`, `IsSandboxed`, `HasSeparateSpaces` (`com.apple.spaces` / `spans-displays`), `DisplayServer` (`Quartz` vs `Headless`).
  - [ ] Ánh xạ sang `PlatformCapabilities` (`SupportsVirtualDesktopOverlay = not HasSeparateSpaces`, `SupportsProgrammaticGlobalHotkeys = true`, `SupportsSystemTray = true`).
  - [ ] Viết unit test kiểm tra mọi nhánh phát hiện môi trường.

---

### `PM2.02` — `MacTccPermissionHelper` (Screen Recording & Accessibility)
- **Thiết kế liên kết:**
  - [01_02_TccPermissionsAndEnvironment.md](file:///Users/lmo1720/Self-App/FShot/docs/2.Design/Phase3/01_Platform_MacOS_Core/01_02_TccPermissionsAndEnvironment.md) (mục 2)
- **Checklist:**
  - [ ] P/Invoke `CGPreflightScreenCaptureAccess`, `CGRequestScreenCaptureAccess` (`CoreGraphics`) và `AXIsProcessTrusted` (`ApplicationServices`).
  - [ ] Thêm hàm trả deep link mở đúng trang cài đặt (`x-apple.systempreferences:com.apple.preference.security?Privacy_ScreenCapture`).
  - [ ] Đảm bảo cơ chế **chỉ gọi request tối đa 1 lần** và **không cache vĩnh viễn** `true` (phục vụ prompt định kỳ macOS 15+).

---

### `PM2.03` — `MacPlatformPaths`
- **Thiết kế liên kết:**
  - [01_03_PathsIpcStartupAndSystemServices.md](file:///Users/lmo1720/Self-App/FShot/docs/2.Design/Phase3/01_Platform_MacOS_Core/01_03_PathsIpcStartupAndSystemServices.md) (mục 1.1)
  - [01_03_SystemIntegrationContracts.md](file:///Users/lmo1720/Self-App/FShot/docs/2.Design/Phase2/01_Platform_Abstractions/01_03_SystemIntegrationContracts.md) (mục 1.1)
- **Checklist:**
  - [ ] Cài đặt `IPlatformPaths`: `~/Library/Application Support/FShot`, `~/Library/Caches/FShot`, `~/Library/Logs/FShot`, `$TMPDIR/fshot` (hoặc fallback `/tmp/fshot-<uid>`), `~/Pictures`, `~/.config/flameshot/flameshot.ini`.
  - [ ] Viết unit test kiểm chứng đường dẫn đầy đủ, không rỗng và không phụ thuộc cwd.

---

### `PM2.04` — `MacPackageInfo`
- **Thiết kế liên kết:**
  - [01_03_PathsIpcStartupAndSystemServices.md](file:///Users/lmo1720/Self-App/FShot/docs/2.Design/Phase3/01_Platform_MacOS_Core/01_03_PathsIpcStartupAndSystemServices.md) (mục 1.2)
- **Checklist:**
  - [ ] Phân loại `MacAppBundle` (khi chạy trong `*.app/Contents/MacOS/`) vs `Unpackaged`.
  - [ ] Kiểm tra `IsSandboxed` qua `APP_SANDBOX_CONTAINER_ID`.
  - [ ] Đọc `CFBundleShortVersionString` từ `Info.plist` (fallback sang version của entry assembly).
  - [ ] Viết unit test cho các trường hợp `.app` giả lập và unpackaged.

---

### `PM2.05` — `MacSingleInstanceService` (Unix Domain Socket, `sun_path` ≤ 104 byte)
- **Thiết kế liên kết:**
  - [01_03_PathsIpcStartupAndSystemServices.md](file:///Users/lmo1720/Self-App/FShot/docs/2.Design/Phase3/01_Platform_MacOS_Core/01_03_PathsIpcStartupAndSystemServices.md) (mục 2)
  - [04_03_UnixSocketSingleInstance.md](file:///Users/lmo1720/Self-App/FShot/docs/2.Design/Phase2/04_Platform_Linux_Core/04_03_UnixSocketSingleInstance.md) *(kế thừa thiết kế)*
- **Checklist:**
  - [ ] Triển khai listener/client Unix socket với kiểm tra độ dài UTF-8 byte: nếu `<RuntimeDir>/fshot.sock` > 96 byte thì fallback sang `/tmp/fshot-<uid>.sock`.
  - [ ] Đặt quyền `0700` (thư mục) / `0600` (file socket), tự phục hồi stale socket sau crash (`ConnectionRefused` → xóa & bind lại).
  - [ ] Truyền JSON `IpcMessage` kèm `WorkingDirectory`; đăng ký dọn socket khi dispose / `SIGTERM` / `SIGINT`.
  - [ ] Viết unit test: forward 2 instance, `--allow-multiple`, stale socket và `$TMPDIR` rất dài (> 100 byte).

---

### `PM2.06` — `MacStartupService` (`SMAppService` + Fallback `LaunchAgents`)
- **Thiết kế liên kết:**
  - [01_03_PathsIpcStartupAndSystemServices.md](file:///Users/lmo1720/Self-App/FShot/docs/2.Design/Phase3/01_Platform_MacOS_Core/01_03_PathsIpcStartupAndSystemServices.md) (mục 3)
- **Checklist:**
  - [ ] Nhánh `MacAppBundle` + macOS 13+: gọi `SMAppService.mainApp` qua native shim; ánh xạ `requiresApproval` → `StartupError.DisabledByUserInSystemSettings`.
  - [ ] Nhánh fallback (`Unpackaged` hoặc macOS < 13): tạo/xóa `~/Library/LaunchAgents/org.fshot.FShot.plist` (`RunAtLoad = true`, `LimitLoadToSessionType = Aqua`).
  - [ ] Viết unit test kiểm tra sinh/xóa plist và escape đường dẫn có dấu cách.

---

### `PM2.07` — `MacClipboardService` (`NSPasteboard`)
- **Thiết kế liên kết:**
  - [01_03_PathsIpcStartupAndSystemServices.md](file:///Users/lmo1720/Self-App/FShot/docs/2.Design/Phase3/01_Platform_MacOS_Core/01_03_PathsIpcStartupAndSystemServices.md) (mục 4)
- **Checklist:**
  - [ ] Bổ sung hàm ghi PNG (`public.png`) và UTF-8 text (`public.utf8-plain-text`) vào `libfshot_macos.dylib`.
  - [ ] Triển khai `SetImagePngAsync` và `SetTextAsync` (gọi `clearContents()` trước khi ghi).
  - [ ] Verify runtime: chạy CLI one-shot ghi ảnh/text rồi thoát, sau đó `Cmd+V` vào Notes/Preview xác nhận dữ liệu vẫn còn.

---

### `PM2.08` — `MacFileExplorerService` (Finder `open -R`)
- **Thiết kế liên kết:**
  - [01_03_PathsIpcStartupAndSystemServices.md](file:///Users/lmo1720/Self-App/FShot/docs/2.Design/Phase3/01_Platform_MacOS_Core/01_03_PathsIpcStartupAndSystemServices.md) (mục 5)
- **Checklist:**
  - [ ] Dùng `/usr/bin/open` với `ArgumentList` (không ghép chuỗi shell) cho `OpenFolder`, `RevealFile` (`-R`), `OpenUrl`.
  - [ ] Kiểm duyệt scheme hợp lệ cho `OpenUrl` (`http`, `https`, `x-apple.systempreferences`).
  - [ ] Viết unit test kiểm tra validate URL scheme và xử lý đường dẫn không tồn tại trả `false` (không ném exception).

---

### `PM2.09` — `MacNotificationService` (`UNUserNotificationCenter` + Fallback UI)
- **Thiết kế liên kết:**
  - [01_03_PathsIpcStartupAndSystemServices.md](file:///Users/lmo1720/Self-App/FShot/docs/2.Design/Phase3/01_Platform_MacOS_Core/01_03_PathsIpcStartupAndSystemServices.md) (mục 6)
- **Checklist:**
  - [ ] Chỉ khởi tạo `UNUserNotificationCenter` khi `PackagingKind = MacAppBundle` (tránh Objective-C exception trên raw executable).
  - [ ] Gắn `SavedFilePath` vào `userInfo` để click notification gọi `MacFileExplorerService.RevealFile`.
  - [ ] Khi không phải `.app` bundle hoặc thiếu quyền notification → tự động gọi `AvaloniaNotificationService` fallback.
  - [ ] Verify runtime trên bản dev unpackaged thấy fallback UI hoạt động sạch sẽ, không crash.
