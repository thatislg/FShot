# Nghiên cứu Kỹ thuật, Ràng buộc Kế thừa & Đóng gói cho macOS

> Tài liệu này tổng hợp các vấn đề kỹ thuật đặc thù khi triển khai `FShot.Platform.MacOS` (Phase 3), bám sát kiến trúc cross-platform đã hoàn thiện ở Phase 1 (Windows) và Phase 2 (Linux).  
> **Nguyên tắc tối thượng:** macOS là nền tảng triển khai sau cùng — **tuyệt đối không sửa đổi, phá vỡ hoặc làm thay đổi hành vi** của các tầng Windows và Linux đã xây dựng; chỉ **kế thừa** các hợp đồng hiện có.  
> Chỉ chứa **phân tích kiến trúc, phương án thiết kế và quyết định kỹ thuật** — không chứa code implementation mẫu.

---

## 1. Bối cảnh & Ràng buộc Không Hồi quy (Zero-Regression Constraint)

Qua rà soát hiện trạng repository sau Phase 2:

| Project / Tầng | Trạng thái sau Phase 2 | Nguyên tắc khi làm Phase 3 (macOS) |
| :--- | :--- | :--- |
| `FShot.Core` | Pure F# (`net8.0`), không phụ thuộc OS | **Đóng băng — không chỉnh sửa.** |
| `FShot.Rendering.Skia` | `net8.0`, SkiaSharp 4.152.0 đa nền tảng | **Đóng băng — không chỉnh sửa** (chỉ tái sử dụng renderer & icon). |
| `FShot.Platform.Abstractions` | Đã có sẵn `OsKind.MacOS`, `DisplayServerKind.Quartz`, `PackagingKind.MacAppBundle`, `KeyModifiers.Meta` | **Chỉ kế thừa, không sửa chữ ký interface cũ.** |
| `FShot.Platform.Common` | `ConfigStore`, `FlameshotIniParser`, `FlameshotConfigMigrator`, `HotkeyParser`, `TrayIcon` | **Chỉ kế thừa nguyên trạng.** |
| `FShot.Platform.Win32` | Đã phát hành ổn định | **Cấm chạm vào.** |
| `FShot.Platform.Linux` | Đã hoàn tất X11/Wayland & CI/CD | **Cấm chạm vào.** |
| `FShot.Platform.MacOS` | Project mới (`net8.0`) | **Toàn bộ logic đặc thù macOS nằm cô lập tại đây.** |
| `FShot.UI` | Đã tách hoàn toàn qua `PlatformServices` / `PlatformRuntime` | Chỉ bổ sung nhánh điều kiện `MACOS` tối thiểu ở Composition Root & `.fsproj`, không thay đổi logic chung của Windows/Linux. |

---

## 2. Những Thách thức Cốt lõi Đặc thù của macOS

Khác với Windows (Win32 thống nhất) và Linux (chia X11/Wayland), macOS có 5 đặc thù lớn ảnh hưởng trực tiếp tới ứng dụng chụp màn hình:

1. **Hệ thống quyền TCC (Transparency, Consent, and Control):**
   - Quyền **Screen Recording** là bắt buộc để chụp màn hình và không thể tự động cấp bằng code. Sau khi người dùng bật quyền lần đầu trong System Settings, macOS thường yêu cầu **khởi động lại tiến trình** thì quyền mới có hiệu lực.
   - Quyền **Accessibility** là bắt buộc nếu dùng `CGEventTap` để nghe phím tắt toàn cục.
   - Mọi luồng thất bại vì thiếu quyền phải trả về `CaptureError.PermissionDenied` hoặc trạng thái phím tắt rõ ràng kèm hướng dẫn người dùng, tuyệt đối không crash hoặc lặp dialog vô hạn.

2. **Hệ tọa độ & Mixed-DPI (AppKit vs CoreGraphics):**
   - AppKit (`NSScreen`) đặt gốc `(0, 0)` ở **góc dưới-trái (bottom-left)** của màn hình chính và trục `Y` hướng lên trên.
   - CoreGraphics (`CGDisplayBounds`), Avalonia và `FShot.Core.Geometry` đều đặt gốc ở **góc trên-trái (top-left)** và trục `Y` hướng xuống dưới.
   - MacBook màn hình Retina (`backingScaleFactor = 2.0`) kết hợp màn hình ngoài (`1.0` hoặc `2.0`) tạo ra bài toán mixed-DPI và màu sắc (`Display P3` so với `sRGB`).

3. **Spaces, Fullscreen Apps & Notch:**
   - Mặc định macOS bật **"Displays have separate Spaces"** — cửa sổ trải dài qua ranh giới hai màn hình sẽ bị cắt cụt ở mép màn hình.
   - Cửa sổ overlay muốn phủ lên cả menu bar, Dock và các ứng dụng đang chạy fullscreen phải dùng đúng Window Level và Collection Behavior đặc thù của AppKit.
   - Các dòng MacBook Pro/Air đời mới có vùng khuyết camera (**notch**), cần tính `safeAreaInsets` để toolbar không bị che khuất.

4. **Bàn phím Mac & Phím tắt Hệ thống:**
   - Bàn phím Mac không có phím `PrintScreen`.
   - Các tổ hợp `Cmd+Shift+3`, `Cmd+Shift+4`, `Cmd+Shift+5` đã bị macOS chiếm dụng mặc định.
   - Nhãn phím bổ trợ khác Windows/Linux (`Cmd`, `Option`, `Control`).

5. **Phân phối, Ký số (Code Signing) & Notarization:**
   - Để dùng được các API gốc như `SMAppService` (Login Item) và `UNUserNotificationCenter` (Native Notifications), ứng dụng phải được đóng gói thành **`.app` bundle** có `Info.plist` và `CFBundleIdentifier` hợp lệ.
   - Gatekeeper chặn các binary chưa ký & chưa notarize khi tải từ Internet.

---

## 3. So sánh & Lựa chọn Giải pháp Kỹ thuật Theo Module

| Capability / Vấn đề | Lựa chọn đề xuất | Lý do & Lưu ý |
| :--- | :--- | :--- |
| **Target Framework (`FShot.Platform.MacOS`)** | **`net8.0`** + P/Invoke tới framework hệ thống (`CoreGraphics`, `AppKit`, `Carbon`, `ScreenCaptureKit` qua Objective-C bridge / native shim nhỏ nếu cần) | Tránh phụ thuộc workload `net8.0-macos` vốn dễ xung đột với `Avalonia.Desktop` 12.1.2. Giữ đồng bộ TFM với `Abstractions`, `Common`, `Linux`. |
| **Chụp màn hình (`ICaptureService`)** | **`ScreenCaptureKit`** (`SCScreenshotManager` trên macOS 14+, `SCStream` single-frame trên macOS 12.3–13.x), fallback **`CGDisplayCreateImage`** trên macOS cũ hơn | `CGDisplayCreateImage` đã bị Apple deprecate trên macOS 14/15; `ScreenCaptureKit` là chuẩn chính thức và cho tốc độ + color accuracy tốt nhất. |
| **Màn hình & DPI (`IScreenEnumerator`)** | **`CGGetActiveDisplayList` / `CGDisplayBounds`** kết hợp **`NSScreen`** (đọc `backingScaleFactor`, `localizedName`, `safeAreaInsets`) và đối chiếu `Avalonia.Screens` | `CGDisplayBounds` cùng hệ trục top-left với F-Shot, giảm sai số chuyển đổi; `NSScreen` bổ sung thông tin DPI và vùng notch. |
| **Overlay đa màn hình (`IOverlayWindowPositioner`)** | **Per-Monitor Fullscreen Coordinator** (tương tự Mô hình 2 đã thiết kế cho Wayland) | Tương thích tốt với *Displays have separate Spaces*, mixed-DPI và fullscreen Spaces. Không bị cắt cửa sổ ở ranh giới màn hình. |
| **Phím tắt toàn cục (`IGlobalHotkeyService`)** | Ưu tiên **Carbon `RegisterEventHotKey`** (mặc định), tùy chọn nâng cao `CGEventTap` sau này | `RegisterEventHotKey` **không yêu cầu quyền Accessibility**, ổn định, ít bị TCC chặn; đủ tốt cho mọi tổ hợp phím có modifier (`Cmd+Shift+X`, `Ctrl+Alt+S`...). |
| **Clipboard (`IClipboardService`)** | **`NSPasteboard`** (`public.png`, `public.utf8-plain-text`) + hỗ trợ Avalonia Clipboard khi có cửa sổ | Khác với X11/Wayland, `NSPasteboard` do macOS tự giữ dữ liệu sau khi tiến trình thoát → CLI one-shot (`fshot full -c`) không bị mất clipboard. |
| **Single Instance & IPC (`ISingleInstanceService`)** | **Unix Domain Socket** tại `$TMPDIR/fshot` (kế thừa thiết kế Linux) | Không cần cơ chế mới phức tạp. Lưu ý giới hạn `sun_path` trên macOS là **104 byte** (ngắn hơn 108 byte trên Linux). |
| **Tự khởi động (`IStartupService`)** | **`SMAppService.mainApp`** (macOS 13+ khi chạy trong `.app`), fallback **`~/Library/LaunchAgents/*.plist`** | Tuân thủ chuẩn hiện hành của macOS Ventura/Sonoma/Sequoia mà vẫn chạy được khi dev unpackaged. |
| **Thông báo (`INotificationService`)** | **`UNUserNotificationCenter`** (khi chạy trong `.app` bundle đã ký), fallback **`NotificationWindow`** của Avalonia | Tận dụng sẵn fallback UI chung của `FShot.UI` khi chạy dev hoặc binary chưa ký. |
| **Trình quản lý file (`IFileExplorerService`)** | Lệnh hệ thống `open <dir>`, `open -R <file>`, `open <url>` | Đơn giản, tích hợp tự nhiên với Finder và trình duyệt mặc định. |

---

## 4. Rủi ro Kỹ thuật Cần Xác minh Sớm (PoC Checklist)

Trước khi bước vào triển khai đại trà trên macOS, cần chạy 4 phép kiểm chứng nhỏ trên máy Mac thực tế (ưu tiên Apple Silicon):
1. `FShot.UI` (`net8.0`, `Avalonia 12.1.2`) build & mở cửa sổ trắng trên `osx-arm64` kèm `SkiaSharp` + `HarfBuzzSharp` native assets macOS.
2. Gọi `ScreenCaptureKit` (hoặc native Objective-C shim C ABI gọn nhẹ đóng gói thành `libfshot_macos.dylib`) trả về bitmap 32-bit `Bgra32` trên màn Retina và kiểm tra độ chính xác màu `Display P3` → `sRGB`.
3. Xác nhận cửa sổ overlay với `NSScreenSaverWindowLevel` + `CanJoinAllSpaces` + `FullScreenAuxiliary` phủ đúng lên trên menu bar, Dock và ứng dụng đang ở chế độ Fullscreen Space.
4. Xác nhận `RegisterEventHotKey` nhận đúng phím tắt khi app đang ở chế độ `LSUIElement = true` (menu bar background daemon) mà không cần quyền Accessibility.

---

## 5. Lộ trình Triển khai Đề xuất cho Phase 3 (macOS)

1. **Bước 3.1 — Khung `FShot.Platform.MacOS` & Tích hợp Build Độc lập:** tạo project, `FShot.MacOS.slnf`, nhánh `MACOS` cô lập trong `FShot.UI.fsproj` và `Program.fs`; đảm bảo `dotnet test` trên Windows/Linux không bị ảnh hưởng.
2. **Bước 3.2 — Tầng Core macOS:** TCC helper, `MacPlatformPaths`, `MacPackageInfo`, Unix Socket single-instance, `NSPasteboard`, Finder `open`, `SMAppService`/LaunchAgent, `UNUserNotificationCenter` + fallback UI.
3. **Bước 3.3 — Chụp màn hình, Màn hình & Overlay:** `MacScreenEnumerator`, `ScreenCaptureKit` capture (+ fallback), color space conversion, Per-monitor fullscreen overlay & xử lý notch/Spaces.
4. **Bước 3.4 — Phím tắt toàn cục & Tinh chỉnh UX:** `RegisterEventHotKey`, menu bar template icon, `LSUIElement`, kiểm tra phím tắt `Cmd+*` và hiển thị font tiếng Việt/Nhật.
5. **Bước 3.5 — Đóng gói & CI/CD macOS:** `packaging/macos/` (`.app` bundle, `Info.plist`, `.icns`, `.dmg`), Code Signing + Notarization, GitHub Actions runner `macos-latest`.
