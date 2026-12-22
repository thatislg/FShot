# ExecutionPlanAndTesting — Lộ trình Triển khai, Ma trận Kiểm thử & Bảo toàn Windows/Linux

> Tài liệu này quy định lộ trình thực thi Phase 3 (macOS), các kịch bản kiểm thử bắt buộc trên phần cứng macOS thực tế và checklist xác minh **không hồi quy** đối với Windows và Linux.

---

## 1. Lộ trình Triển khai Theo Sub-Phase

| Sub-Phase | Phạm vi công việc | Điều kiện hoàn tất (Exit Criteria) |
| :--- | :--- | :--- |
| **PM3.01 — Khung & Build** | Tạo `FShot.Platform.MacOS` (`net8.0`), `FShot.MacOS.slnf`, thêm nhánh điều kiện tối thiểu `MACOS` trong `FShot.UI.fsproj` và `Program.fs`. | `dotnet test FShot.MacOS.slnf` chạy xanh trên macOS; CI Windows & Linux giữ nguyên màu xanh. |
| **PM3.02 — Tầng Core macOS** | `MacEnvironmentDetector`, `MacTccPermissionHelper`, `MacPlatformPaths`, `MacPackageInfo`, `MacSingleInstanceService` (Unix socket <= 104B), `MacClipboardService` (`NSPasteboard`), `MacFileExplorerService` (`open -R`), `MacStartupService`, `MacNotificationService` (+ fallback UI). | Daemon chạy nền 1 instance duy nhất, CLI forward lệnh đúng, copy/save/reveal Finder hoạt động, `config.json` đọc/ghi chuẩn ở `~/Library/Application Support/FShot`. |
| **PM3.03 — Màn hình, Chụp & Overlay** | Native shim (`libfshot_macos.dylib`), `MacScreenEnumerator` (Top-Left mapping + DPI + notch), `MacCaptureService` (`ScreenCaptureKit` + `sRGB` color-match + fallback), `MacOverlayWindowPositioner` (Per-Monitor Fullscreen + `NSScreenSaverWindowLevel` + Spaces). | Chụp sắc nét 1:1 trên Retina & màn ngoài, màu sắc không lệch `Display P3`, overlay phủ kín menu bar/Dock/fullscreen Spaces, không bị notch che toolbar. |
| **PM3.04 — Phím tắt & UX** | `MacGlobalHotkeyService` (Carbon `RegisterEventHotKey`, dynamic rebind skip-if-unchanged), `LSUIElement = true`, Tray template icon, kiểm tra phím tắt `Cmd+*` & font tiếng Việt/Nhật. | Bấm phím tắt mở overlay tức thì khi app đang chạy nền không cần quyền Accessibility; icon menu bar đổi màu đúng theo Light/Dark mode. |
| **PM3.05 — Đóng gói & CI** | `packaging/macos/` (`Info.plist`, `entitlements.plist`, `.icns`, `build-app.sh`, `build-dmg.sh`, `sign-and-notarize.sh`), `.github/workflows/macos-build.yml`. | Cài đặt `.dmg` vào `/Applications`, mở được sạch sẽ (đã ký/notarize nếu có chứng chỉ Apple). |

---

## 2. Ma trận Kiểm thử Đặc thù macOS

| Nhóm kiểm thử | Kịch bản bắt buộc | Kết quả mong đợi |
| :--- | :--- | :--- |
| **TCC Permissions** | Chạy lần đầu chưa cấp Screen Recording; cấp quyền rồi relaunch; từ chối quyền trên prompt định kỳ macOS 15+. | Không crash, không chụp ảnh wallpaper rỗng; trả `PermissionDenied` kèm hướng dẫn mở đúng trang System Settings. |
| **Màn hình & Tọa độ** | 1 màn MacBook Retina (`2x`); 2 màn Mixed-DPI (MacBook `2x` + màn ngoài `1x`, đặt bên trái có tọa độ `X < 0`); gập nắp (clamshell). | Vùng cắt pixel khớp chính xác 100% vị trí kéo chọn trên cả 2 màn hình. |
| **Color Space** | Chụp một ô màu đỏ/xanh lá tươi trên màn MacBook `Display P3` rồi dán vào Preview/Chrome và mở lại trên Windows/Linux. | Màu sắc nhất quán, không bị bạc màu hoặc quá bão hòa. |
| **Spaces & Fullscreen** | Mở Safari/VS Code/YouTube ở chế độ macOS Fullscreen Space → bấm phím tắt chụp. | Overlay xuất hiện ngay trên Space hiện tại, không bị nhảy về Desktop chính. |
| **Notch** | Kéo vùng chọn sát mép trên cùng màn hình MacBook Pro 14"/16" hoặc MacBook Air M2+. | Toolbar không bị vùng khuyết camera che mất. |
| **Auto-Hide Menu Bar / Dock** | Bật *Automatically hide and show the menu bar / Dock* → rê chuột sát mép trong khi đang chọn vùng. | Menu bar và Dock không bật lên đè vào vùng chọn. |
| **Clipboard One-Shot** | Chạy CLI `fshot full -c` từ Terminal (app thoát ngay sau đó) rồi `Cmd+V` vào Notes/Slack. | Ảnh vẫn dán được đầy đủ (do `NSPasteboard` lưu bền vững). |
| **Unix Socket Path** | Kiểm thử với `$TMPDIR` rất dài (> 90 ký tự). | Tự fallback về `/tmp/fshot-<uid>.sock`, không gặp lỗi `ENAMETOOLONG` (`sun_path` 104 byte). |
| **Global Hotkeys** | Kiểm tra `Cmd+Shift+X` khi đang ở app khác; sửa phím tắt trong Settings; kiểm tra xung đột `Cmd+Shift+4`. | Nhận phím không cần Accessibility; báo xung đột rõ ràng; không lag khi mở lại Settings. |
| **Font Việt & Nhật** | Chuyển ngôn ngữ sang `vi` và `ja`; dùng `TextTool` gõ dấu tiếng Việt & ký tự Kanji/Kana. | Chữ sắc nét, không lỗi ô vuông (tofu). |

---

## 3. Checklist Bảo toàn Windows & Linux (Zero-Regression Verification)

Trước khi merge bất kỳ Pull Request nào của Phase 3:
- [ ] `git diff src/FShot.Platform.Win32/` **rỗng** (0 dòng thay đổi).
- [ ] `git diff src/FShot.Platform.Linux/` **rỗng** (0 dòng thay đổi).
- [ ] `git diff src/FShot.Core/ src/FShot.Rendering.Skia/ src/FShot.Platform.Abstractions/ src/FShot.Platform.Common/` **rỗng** (0 dòng thay đổi).
- [ ] `git diff FShot.Packaging/ packaging/linux/` **rỗng** (0 dòng thay đổi).
- [ ] Trong `src/FShot.UI/`, chỉ có thêm nhánh điều kiện `IsOSPlatform('OSX')` / `MACOS` trong `FShot.UI.fsproj` và `Program.fs`.
- [ ] Toàn bộ test & build Windows CI và Linux CI (`FShot.Linux.slnf`) tiếp tục pass nguyên trạng.
