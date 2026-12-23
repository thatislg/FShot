# F-Shot — Rà soát sẵn sàng lên Microsoft Store (16/12/2026)

- **Bổ sung cho:** `03_32_Store_Release_Checklist.md` (checklist đó vẫn đúng; tài liệu này ghi những gì kiểm tra thực tế trong code và những điểm 03_32 chưa có).
- **Kết luận nhanh:** Nền tảng là **Windows / Microsoft Store**, đóng gói **MSIX** qua `FShot.Packaging.wapproj` đã chạy được (bản thử `0.1.3.0`). Còn **4 việc chặn** trước khi nộp, cộng vài việc nên làm.

---

## A. Việc CHẶN (phải xong trước khi nộp)

### A1. Identity & tên hiển thị trong `Package.appxmanifest` — *cần anh cung cấp*
Hiện tại: `Publisher="CN=NTQJ-"`, `PublisherDisplayName="NTQJ-"`, `DisplayName="FShot.Packaging"`, `Description="FShot.Packaging"`.
- [ ] Đăng ký tài khoản Partner Center (cá nhân hiện **miễn phí**) và **đặt tên app** (F-Shot / FShot…).
- [ ] VS → `FShot.Packaging` → Publish → **Associate App with the Store** để tự điền `Identity Name`, `Publisher`, `PublisherDisplayName`.
- [ ] Sửa `DisplayName` (ở `Properties` và `uap:VisualElements`) và `Description` thành tên/mô tả thật. Store sẽ từ chối nếu tên trong gói khác tên đã đặt.

### A2. Icon vẫn là placeholder của template Visual Studio
Các file trong `FShot.Packaging/Images/` chỉ 1–3 KB, đúng kích thước template mặc định; icon thật `assets/icons/FShot-AppIcon-1024.png` chưa được dùng. Chỉ có `scale-200`.
- [ ] Sinh lại bộ asset từ icon 1024 px: `Square44x44Logo` (scale 100/125/150/200/400 + `targetsize-16/24/32/48/256` cả `_altform-unplated`), `Square150x150Logo`, `Wide310x150Logo`, `StoreLogo` (50×50 các scale), `SplashScreen`, `LockScreenLogo`.
- [ ] Đặt `BackgroundColor` hợp lý (đang `transparent`, OK nếu icon có nền rõ).

### A3. "Khởi động cùng Windows" sẽ KHÔNG chạy khi cài bằng MSIX
`StartupRegistration.fs` ghi vào `HKCU\...\Run` với đường dẫn exe. Trong gói MSIX, ghi HKCU bị ảo hóa vào hive riêng của package nên Windows không đọc khóa này lúc đăng nhập; đường dẫn exe cũng nằm trong `WindowsApps` và đổi theo version.
- [ ] Thêm extension `desktop:StartupTask` vào manifest và dùng API `Windows.ApplicationModel.StartupTask` (project đã target `net8.0-windows10.0.19041.0` nên gọi được) khi chạy dạng packaged; giữ nhánh Registry cho bản zip/portable.
- [ ] Lưu ý: StartupTask có thể bị người dùng tắt trong Task Manager → UI cần hiển thị trạng thái `DisabledByUser`.

### A4. Tài liệu bắt buộc trên Partner Center — *cần anh quyết nội dung*
- [ ] **Privacy policy** (URL công khai). App chụp màn hình và đọc clipboard nên nên có, dù không gửi dữ liệu đi đâu. Có thể host trên GitHub Pages.
- [ ] **Store listing**: mô tả ngắn/dài, tối thiểu 1 ảnh chụp màn hình (khuyến nghị 1920×1080), từ khóa. Giao diện có vi/en/ja → nên làm listing cả 3 ngôn ngữ.
- [ ] **Age rating** (bảng hỏi IARC) — trả lời trong Partner Center.
- [ ] **Notes for certification**: giải trình `runFullTrust` và low-level keyboard hook (mẫu có sẵn ở 03_32 mục 2.4).

---

## B. NÊN làm (không chặn nhưng dễ bị phản hồi xấu/ lỗi sau)

| # | Việc | Hiện trạng | Đề xuất |
|---|------|-----------|---------|
| B1 | Bỏ quyền `internetClient` | Không thấy code mạng nào (Imgur upload chưa làm) | Xóa khỏi manifest |
| B2 | Đồng bộ version | Manifest `0.1.3.0`, `FShot.UI.fsproj` `0.1.0`, About hard-code `0.1.0` | Chọn `1.0.0.0` cho bản Store; About đọc version từ assembly/package |
| B3 | .NET 8 đã hết hỗ trợ (10/11/2026) | `global.json` 8.0.425 | Không chặn certification, nhưng nên lên **.NET 10 LTS** trước hoặc ngay sau bản 1.0 |
| B4 | Khóa ký tạm trong git | `FShot.Packaging_TemporaryKey.pfx` đang được commit | Store tự ký lại gói nên pfx chỉ dùng thử. Gỡ khỏi git + thêm `*.pfx` vào `.gitignore` (nhất là nếu repo public) |
| B5 | Rác build trong git | `FShot.Packaging.assets.cache` được commit; `dist/` là bản Avalonia 11 cũ | Gỡ khỏi git / dọn |
| B6 | Cấu hình & log | Config ở `%APPDATA%\FShot`, log ở `%TEMP%\FShot\logs` | Chạy được trong MSIX (bị chuyển vào thư mục riêng của package, mất khi gỡ app). Chấp nhận được; ghi trong privacy policy |
| B7 | Migrate cấu hình Flameshot | Đọc file thật của Flameshot | Đọc vẫn chạy trong MSIX. Test lại trên bản cài từ Store |
| B8 | Tên & thương hiệu | Lấy cảm hứng từ Flameshot (GPL) | Không dùng tên/logo Flameshot trong tên app, icon, ảnh listing; chỉ ghi "inspired by". Thư mục `flameshot/` không được commit/đóng gói → OK |
| B9 | Kiến trúc | Chỉ bundle x64 | Có thể thêm ARM64 sau (fsproj đã khai RID `win-arm64`) |

---

## C. Quy trình nộp (sau khi xong A)
1. Release | x64 → Create App Packages → *Microsoft Store under existing name* → ra `.msixupload`.
2. Kiểm tra XAML đã biên dịch (03_32 mục 2.5) và **chạy WACK** → PASSED.
3. Cài thử bản `.msix` trên máy sạch: phím PrintScreen, tray, startup, save vào Pictures, clipboard, đổi ngôn ngữ, gỡ cài đặt.
4. Partner Center: upload gói, listing, privacy URL, age rating, certification notes → Submit. Thường duyệt trong 1–3 ngày.

## D. Cần anh cung cấp / quyết định
1. Đăng ký Partner Center dưới **cá nhân** hay **công ty**? (Publisher hiện là `NTQJ-`.) Tên app muốn đặt?
2. Giá: miễn phí? Thị trường: toàn cầu?
3. Nơi host privacy policy (GitHub Pages của repo?).
4. Có cho em sửa code cho A2, A3, B1, B2, B4 không?

**Nguồn:** [Đăng ký nhà phát triển cá nhân miễn phí](https://blogs.windows.com/windowsdeveloper/2025/09/10/free-developer-registration-for-individual-developers-on-microsoft-store/) · [Mở tài khoản Partner Center](https://learn.microsoft.com/windows/apps/publish/partner-center/opening-a-developer-account) · [StartupTask API](https://learn.microsoft.com/uwp/api/Windows.ApplicationModel.StartupTask) · [Startup trong MSIX](https://www.advancedinstaller.com/startup-programs-msix.html)
