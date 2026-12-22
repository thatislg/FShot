# AppBundleSigningAndDistribution — Đóng gói `.app`/`.dmg`, Code Signing, Notarization & CI/CD

> Tài liệu này thiết kế quy trình đóng gói, ký số và phân phối bản **macOS (`osx-arm64` & `osx-x64`)** hoàn toàn tách biệt trong `packaging/macos/`, không chạm tới `FShot.Packaging/` (Windows MSIX) hay `packaging/linux/`.

---

## 1. Cấu trúc Thư mục Đóng gói macOS Độc lập

```
packaging/
└── macos/
    ├── Info.plist.template            (Bundle ID, version, LSUIElement, NSHighResolutionCapable, usage descriptions)
    ├── entitlements.plist             (Hardened Runtime entitlements tối thiểu cho F-Shot)
    ├── assets/
    │   └── AppIcon.icns               (Sinh từ icon gốc trong assets/icons/ — 16x16 đến 512x512@2x)
    ├── build-app.sh                   (Publish .NET 8 self-contained + compile shim + lắp ráp FShot.app)
    ├── build-dmg.sh                   (Tạo file cài đặt FShot-<ver>-<arch>.dmg kéo-thả vào /Applications)
    └── sign-and-notarize.sh           (codesign --options runtime + notarytool + stapler)
```

---

## 2. Đặc tả Cấu trúc `FShot.app` Bundle & `Info.plist`

```
FShot.app/
└── Contents/
    ├── Info.plist
    ├── MacOS/
    │   ├── FShot.UI                   (hoặc fshot — binary .NET 8 self-contained)
    │   └── libfshot_macos.dylib       (native shim Objective-C mỏng)
    └── Resources/
        └── AppIcon.icns
```

### Các khóa bắt buộc trong `Info.plist`
| Khóa | Giá trị | Ý nghĩa |
| :--- | :--- | :--- |
| `CFBundleIdentifier` | `org.fshot.FShot` | Khớp AppID thống nhất với Linux (`org.fshot.FShot`). |
| `CFBundleName` / `CFBundleDisplayName` | `F-Shot` | Tên hiển thị trên macOS menu bar, Finder, System Settings. |
| `CFBundleShortVersionString` | Theo version phát hành (VD `1.0.2`) | Đọc bởi `MacPackageInfo.DisplayVersion`. |
| `CFBundlePackageType` | `APPL` | Khai báo ứng dụng macOS chuẩn. |
| `LSMinimumSystemVersion` | `12.3` | Phiên bản tối thiểu hỗ trợ `ScreenCaptureKit` (hoặc `11.0` nếu ưu tiên fallback `CGDisplayCreateImage`). |
| `NSHighResolutionCapable` | `true` | Bắt buộc để Avalonia/SkiaSharp render sắc nét Retina `2x`. |
| `LSUIElement` | `true` | Chạy dạng menu bar utility, không chiếm chỗ trên Dock. |
| `NSScreenCaptureUsageDescription` | Mô tả đa ngôn ngữ lý do cần quyền Screen Recording | Hiển thị rõ ràng trong prompt quyền riêng tư của macOS. |

---

## 3. Kiến trúc CPU (`osx-arm64`, `osx-x64`, Universal)

- **Giai đoạn đầu:** phát hành riêng **`osx-arm64`** (Apple Silicon M1–M4) và **`osx-x64`** (Intel Mac) bằng `dotnet publish -c Release -r <rid> --self-contained true`.
- **Lưu ý về Native Shim:** `libfshot_macos.dylib` cần biên dịch đúng kiến trúc đích (hoặc gộp Universal `arm64 + x86_64` bằng `lipo`) trước khi đóng gói vào `Contents/MacOS/`.
- Có thể cân nhắc tạo Universal `.app` nếu nhu cầu người dùng muốn 1 file `.dmg` duy nhất, nhưng tách riêng 2 file `.dmg` giúp giảm gần một nửa dung lượng tải xuống.

---

## 4. Code Signing, Hardened Runtime & Notarization

### 4.1 Hardened Runtime Entitlements cho .NET 8 Self-Contained
Khi ký bằng `Developer ID Application` với cờ `--options runtime` (bắt buộc để Apple Notarize), runtime .NET 8 (CoreCLR) yêu cầu các entitlements chuẩn:
- `com.apple.security.cs.allow-jit` (`true`) — cần cho RyuJIT của .NET.
- `com.apple.security.cs.allow-unsigned-executable-memory` (`true`) — cần cho mã máy sinh động bởi JIT.
- `com.apple.security.cs.disable-library-validation` (`true`) — cần nếu nạp các thư viện native `.dylib` (`libSkiaSharp`, `libHarfBuzzSharp`, `libfshot_macos`) trong bundle mà chưa ký cùng team ID. *(Lưu ý: nếu ký toàn bộ `.dylib` trong bundle bằng cùng Developer ID thì có thể tắt cờ này để bảo mật cao hơn).*

### 4.2 Trình tự Ký & Notarize
1. Ký từ **trong ra ngoài** (inside-out): ký toàn bộ file `.dylib` và executable phụ bên trong `Contents/MacOS/` trước → sau đó mới ký toàn bộ `FShot.app` với `--entitlements entitlements.plist --options runtime --timestamp`.
2. Đóng gói `.dmg` và ký tiếp file `.dmg`.
3. Gửi apple notarization qua `xcrun notarytool submit --wait`.
4. Gắn ticket notarization ngoại tuyến bằng `xcrun stapler staple FShot.dmg` để người dùng cài được cả khi offline mà Gatekeeper không cảnh báo "App is damaged".

### 4.3 Đánh giá Kênh Phân phối
| Kênh | Mức độ phù hợp | Ghi chú |
| :--- | :--- | :--- |
| **GitHub Releases (`.dmg`)** | **Chính (Khuyến nghị đầu tiên)** | Tự do triển khai `ScreenCaptureKit`, `SMAppService`, `RegisterEventHotKey`, `open -R` không bị ràng buộc App Sandbox. |
| **Homebrew Cask** | **Rất phù hợp** | Kênh cài đặt phổ biến nhất của developer macOS (`brew install --cask fshot`), chỉ cần link tới `.dmg` đã notarize trên GitHub Releases. |
| **Mac App Store (Sandbox)** | **Đánh giá sau** | Yêu cầu App Sandbox cực kỳ khắt khe; có thể xung đột với đường dẫn `~/Pictures` tự do, LaunchAgents, lưu file tùy ý và một số hành vi phím tắt/IPC. Không nên đặt làm mục tiêu MVP Phase 3. |

---

## 5. Tích hợp GitHub Actions (Tách riêng Workflow)

- **Tuyệt đối không sửa đổi** các workflow CI hiện có của Windows và Linux.
- Tạo workflow mới riêng biệt `.github/workflows/macos-build.yml` chạy trên `macos-latest`:
  - Trigger khi thay đổi trong `src/FShot.Platform.MacOS/**`, `packaging/macos/**`, hoặc khi push tag release.
  - Bước 1: `dotnet build` & `dotnet test` trên `FShot.MacOS.slnf`.
  - Bước 2: Build `libfshot_macos.dylib` + `dotnet publish` (`osx-arm64` / `osx-x64`) → đóng gói `FShot.app` và `.dmg`.
  - Bước 3 (khi đã cấu hình Apple secrets): chạy `sign-and-notarize.sh`.
  - Bước 4: Upload artifact `.dmg` (lưu ý bài học từ Linux commit `6f81ffa`: xuất artifact ra thư mục **không nằm trong `.gitignore`** để `upload-artifact` không bỏ sót!).
