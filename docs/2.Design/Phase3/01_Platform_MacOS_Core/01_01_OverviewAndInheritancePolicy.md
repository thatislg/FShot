# OverviewAndInheritancePolicy — Tổng quan `FShot.Platform.MacOS` & Nguyên tắc Chỉ Kế thừa

> Cụm tài liệu `01_`, `02_`, `03_` và `04_` thiết kế chi tiết project `FShot.Platform.MacOS` (`net8.0`), hiện thực hóa toàn bộ hợp đồng `FShot.Platform.Abstractions` trên macOS (Apple Silicon & Intel).  
> **Cam kết kiến trúc:** Chỉ **kế thừa** các hợp đồng đã có; **không sửa đổi, không phá vỡ và không làm lệch hành vi** của Windows (`FShot.Platform.Win32`) và Linux (`FShot.Platform.Linux`).

---

## 1. Kiến trúc Phân tầng & Ranh giới Không Xâm phạm

```mermaid
flowchart TD
    subgraph Frozen ["Tầng Dùng chung & Nền tảng Cũ (CHỈ ĐỌC / KẾ THỪA)"]
        Core["FShot.Core (net8.0)"]
        Skia["FShot.Rendering.Skia (net8.0)"]
        Abs["FShot.Platform.Abstractions (net8.0)"]
        Common["FShot.Platform.Common (net8.0)"]
        Win32["FShot.Platform.Win32 (Không chạm vào)"]
        Linux["FShot.Platform.Linux (Không chạm vào)"]
    end

    subgraph NewMac ["Tầng Mới Cô lập 100% Cho macOS"]
        Factory["MacPlatformServicesFactory"]
        Env["MacEnvironmentDetector & TccPermissionHelper"]
        CoreSvc["MacPlatformPaths • MacPackageInfo\nMacSingleInstanceService • MacStartupService\nMacClipboardService • MacFileExplorerService\nMacNotificationService"]
        Media["MacScreenEnumerator • MacCaptureService\nMacOverlayWindowPositioner • MacOverlayCoordinator"]
        Input["MacGlobalHotkeyService\n(Carbon RegisterEventHotKey / CGEventTap tùy chọn)"]
        Shim["Native Interop Layer\n(P/Invoke framework macOS hoặc libfshot_macos.dylib)"]
    end

    UI["FShot.UI (Chỉ thêm nhánh #elif MACOS tối thiểu)"]

    Factory --> Env
    Factory --> CoreSvc
    Factory --> Media
    Factory --> Input
    Media --> Shim
    CoreSvc --> Shim
    Input --> Shim

    Factory --> Abs
    CoreSvc --> Common
    Media --> Core
    UI -. "MACOS only" .-> Factory
```

---

## 2. Hợp đồng Bất biến (Zero-Modification Policy)

| Phạm vi | Quy tắc bắt buộc | Kiểm chứng |
| :--- | :--- | :--- |
| **`FShot.Platform.Win32`** | Không sửa, không đổi tên, không di chuyển bất kỳ file nào. | `git diff` không có thay đổi trong `src/FShot.Platform.Win32/`. |
| **`FShot.Platform.Linux`** | Không sửa, không đổi tên, không di chuyển bất kỳ file nào. | `git diff` không có thay đổi trong `src/FShot.Platform.Linux/`. |
| **`FShot.Platform.Abstractions`** | Giữ nguyên 100% chữ ký của mọi interface/type đã công bố (`PlatformServices`, `IPlatformPaths`, `IScreenEnumerator`, `IClipboardService`, `IGlobalHotkeyService`, `ISingleInstanceService`, `IStartupService`, `INotificationService`, `IFileExplorerService`, `IOverlayWindowPositioner`). | `Win32` và `Linux` biên dịch lại không cần sửa 1 dòng code nào. |
| **`FShot.Platform.Common`** | Không thay đổi logic `ConfigStore`, `FlameshotIniParser`, `FlameshotConfigMigrator`, `HotkeyParser`, `TrayIcon`. | Toàn bộ unit test Common xanh trên cả 3 OS. |
| **`FShot.Core` & `FShot.Rendering.Skia`** | Không sửa domain model hay renderer hiện có. | Toàn bộ `FShot.Core.Tests` xanh nguyên trạng. |
| **`FShot.UI`** | Chỉ thêm điều kiện biên dịch/project reference dành riêng cho `MACOS` (xem `03_02_MinimalUiAndBuildIntegration.md`). Mọi hành vi mặc định trên nhánh `WINDOWS` và `LINUX` phải giữ nguyên. | CI Windows và Linux pass mà không đổi snapshot/test nào. |
| **`FShot.Packaging` & `packaging/linux`** | Không chạm vào MSIX `.wapproj`, `.deb`, `AppImage`, hay workflow CI hiện có của Windows/Linux. | Mọi asset macOS đặt tách biệt trong `packaging/macos/`. |

---

## 3. Kế thừa Đầy đủ `PlatformServices` Hiện có

`MacPlatformServicesFactory.create(notificationFallback)` lắp ráp bản ghi bất biến `PlatformServices` mà không thêm trường mới vào hợp đồng chung:

| Trường của `PlatformServices` | Implementation phía macOS | Ghi chú |
| :--- | :--- | :--- |
| `Capabilities` | `MacEnvironmentDetector.buildCapabilities()` | `Os = OsKind.MacOS`, `DisplayServer = DisplayServerKind.Quartz`. |
| `Paths` | `MacPlatformPaths` | Chuẩn thư mục `~/Library/...`. |
| `PackageInfo` | `MacPackageInfo` | Nhận diện `.app` bundle / sandbox / unpackaged. |
| `Screens` | `MacScreenEnumerator` | `CGDisplayBounds` + `NSScreen` + `Avalonia.Screens`. |
| `Capture` | `MacCaptureService` | `ScreenCaptureKit` (+ fallback `CGDisplayCreateImage`). |
| `Clipboard` | `MacClipboardService` | `NSPasteboard` (+ Avalonia Clipboard khi có cửa sổ). |
| `Hotkeys` | `MacGlobalHotkeyService` | Carbon `RegisterEventHotKey` (không cần Accessibility). |
| `SingleInstance` | `MacSingleInstanceService` | Unix Domain Socket (cùng mô hình IPC JSON với Linux). |
| `Startup` | `MacStartupService` | `SMAppService` (macOS 13+) hoặc `LaunchAgents` plist. |
| `FileExplorer` | `MacFileExplorerService` | `open`, `open -R` (Finder), mở URL mặc định. |
| `Notifications` | `MacNotificationService` | `UNUserNotificationCenter` + fallback `AvaloniaNotificationService`. |
| `OverlayPositioner` | `MacOverlayWindowPositioner` | Window level/Spaces + Per-Monitor Fullscreen Coordinator. |

---

## 4. Chiến lược Interop Nội bộ của `FShot.Platform.MacOS`

Trên `net8.0`, các API như `ScreenCaptureKit` và `UNUserNotificationCenter` là framework **Objective-C / Swift** hiện đại, không cung cấp sẵn hàm C phẳng để P/Invoke trực tiếp thuận tiện như `CoreGraphics` hay `Carbon`. Vì vậy, tầng interop nội bộ nên tách rõ 2 nhóm:

1. **P/Invoke trực tiếp (C ABI sẵn có):**
   - `CoreGraphics.framework`: `CGGetActiveDisplayList`, `CGDisplayBounds`, `CGPreflightScreenCaptureAccess`, `CGRequestScreenCaptureAccess`, `CGColorSpaceCreateWithName`, `CGDisplayCreateImage` (fallback).
   - `Carbon.framework` (`HIToolbox`): `RegisterEventHotKey`, `UnregisterEventHotKey`, `InstallEventHandler`.
   - `ApplicationServices.framework`: `AXIsProcessTrusted` / `AXIsProcessTrustedWithOptions` (nếu kiểm tra quyền Accessibility).
2. **Native Shim mỏng (`libfshot_macos.dylib`, C ABI ổn định):**
   - Một thư viện Objective-C nhỏ, chỉ expose các hàm C thuần để gọi `ScreenCaptureKit` (`SCScreenshotManager` / `SCShareableContent`), `NSScreen` (`safeAreaInsets`, `localizedName`, `backingScaleFactor`), `NSWindow` (`level`, `collectionBehavior`), `NSPasteboard`, `SMAppService` và `UNUserNotificationCenter`.
   - **Ưu điểm:** Tránh viết mã `objc_msgSend` mong manh bằng F#, dễ đọc, dễ debug trên Xcode, giữ nguyên TFM `net8.0` không đụng tới workload `net8.0-macos`, và hỗ trợ biên dịch Universal (`arm64` + `x86_64`).
   - Toàn bộ shim đặt bên trong `src/FShot.Platform.MacOS/native/` (hoặc `packaging/macos/`), hoàn toàn vô hình đối với Windows và Linux.

---

## 5. Danh mục Tài liệu trong Cụm `01_Platform_MacOS_Core`

| File | Nội dung thiết kế |
| :--- | :--- |
| `01_01_OverviewAndInheritancePolicy.md` | Kiến trúc phân tầng, bảng cam kết không sửa Windows/Linux, chiến lược interop. |
| `01_02_TccPermissionsAndEnvironment.md` | Bộ nhận diện môi trường macOS, `PlatformCapabilities`, vòng đời quyền TCC (Screen Recording, Accessibility, Notifications). |
| `01_03_PathsIpcStartupAndSystemServices.md` | Thiết kế `Paths`, `PackageInfo`, Unix Socket IPC (giới hạn 104 byte), `Startup`, `Clipboard`, `FileExplorer`, `Notifications`. |
