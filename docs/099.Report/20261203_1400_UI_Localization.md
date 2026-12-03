# Báo cáo thực thi tác vụ: Đa ngôn ngữ toàn bộ giao diện (vi / en / ja) + bảng phím tắt dùng chung

- **File Name:** `20261203_1400_UI_Localization.md`
- **Thời gian hoàn thành:** 2026-12-03 14:00 (JST)
- **Người thực hiện:** Claude (Opus 5.5)
- **Trạng thái:** Completed (chờ build + kiểm thử trên Windows)
- **Trace thiết kế:** `11_12_ShortcutTable_And_Localization.md`, `11_13_UI_Localization.md`
- **Layer thực thi:** `FShot.Platform.Win32` (ConfigStore, TrayIcon) | `FShot.UI` | `FShot.UI.Tests`

---

### 1. Tóm tắt công việc (Summary)
- **Bảng phím tắt dùng chung (11_12):** `ToolbarInteraction.bindings` là nơi duy nhất khai báo phím của toolbar; hàm xử lý phím và tooltip cùng đọc. Ctrl phải trùng đúng (`Ctrl+L`… không còn vô tình chuyển công cụ).
- **Đa ngôn ngữ toàn giao diện (11_13):** cửa sổ Cài đặt, Thông tin, Trình phóng nhanh, Mẫu tên tệp, Chọn màu, Thông báo, menu chuột phải cửa sổ ghim, menu khay, thông báo lỗi cấu hình, thông báo và `--help` của dòng lệnh.
- Bản dịch lưu ở 3 file JSON nhúng (`vi.json`, `en.json`, `ja.json`, 170 khoá); thêm mục 日本語 trong Cài đặt.
- Đổi ngôn ngữ **có hiệu lực ngay** khi bấm Áp dụng: chữ trong XAML tự cập nhật qua markup extension `{l:Tr …}`, chữ đặt từ code được vẽ lại qua sự kiện `Localizer.languageChanged`, menu khay dựng lại.
- Tiếng Nhật: đặt font toàn app ưu tiên Yu Gothic UI / Meiryo UI.

### 2. Chi tiết thay đổi mã nguồn (File Changes)
- `src/FShot.UI/Localization/UiText.fs`: đọc bản dịch từ JSON nhúng (cho phép lồng nhau), `lookup` lùi về tiếng Việt, `resolveLanguage` (auto: ja / vi / còn lại → en).
- `src/FShot.UI/Localization/Localizer.fs` (mới): ngôn ngữ hiện hành, `get` / `format`, `setLanguage` / `applySetting`, sự kiện đổi ngôn ngữ, theo dõi control (tham chiếu yếu) để cập nhật chữ; `TrExtension` cho XAML; font theo ngôn ngữ.
- `src/FShot.UI/Localization/{vi,en,ja}.json` (mới); `FShot.UI.fsproj` nhúng với `LogicalName` cố định.
- `Windows/*.axaml`: thay chữ viết thẳng bằng `{l:Tr …}`.
- `SettingsWindow`, `LauncherWindow`, `FileNameEditor`: vẽ lại chữ đặt từ code khi đổi ngôn ngữ; `NotificationWindow`, `PinWindow`: tra chữ lúc tạo.
- `App.axaml.fs`: đặt ngôn ngữ lúc khởi động và khi Áp dụng; font; chữ menu khay.
- `Program.fs`, `Cli/CliArguments.fs`: đặt ngôn ngữ trước khi phân tích tham số; parser tạo lúc phân tích để `--help` đúng ngôn ngữ.
- `FShot.Platform.Win32/Config/ConfigStore.fs`: trả `ConfigError` thay vì câu tiếng Việt; `ConfigRuntime.describeConfigError` dịch ở tầng UI.
- `FShot.Platform.Win32/Tray/TrayIcon.fs`: `TrayMenuText.NoScreen`, `SetMenuText`.
- `SkiaCanvas/ToolbarInteraction.fs`, `CaptureCanvas.axaml.fs`: bảng phím dùng chung, `HandleNonToolbarKey`; tooltip dùng ngôn ngữ của `Localizer`.
- Test: `LocalizationTests.fs` (mới), `ToolbarInteractionTests.fs` (UT-KEY-01..06, UT-L10N-01..03), `ConfigStoreTests.fs` (theo kiểu lỗi mới).

### 3. Đánh giá tác động kiến trúc (Architectural Check)
- [x] **Domain Purity:** `FShot.Core` không đổi. Tầng Platform không phụ thuộc bảng chữ (menu khay nhận chữ từ UI, lỗi cấu hình trả kiểu lỗi).
- [x] **Resource Management:** Control được theo dõi bằng tham chiếu yếu, dọn khi đổi ngôn ngữ; các cửa sổ huỷ đăng ký sự kiện khi đóng.
- [x] **Contract Integrity:** `ConfigStore.*` đổi kiểu lỗi từ `string` sang `ConfigError` — đã cập nhật mọi nơi gọi và test.

### 4. Kết quả kiểm thử & Nghiệm thu (Acceptance & Verification)
- **Build Status:** Chưa build (môi trường soạn code không có .NET/Windows) — người dùng build.
- **Unit Tests:** Thêm test quét `.axaml` / code đối chiếu khoá, đối chiếu `{0}` giữa 3 ngôn ngữ, đọc JSON nhúng. Đã chạy thử logic quét bằng Python trên mã nguồn: 170 khoá đủ 3 ngôn ngữ, không thiếu khoá, không còn chữ tiếng Việt viết thẳng trong `.axaml`.
- **Manual Verification:** cần kiểm tra theo `11_13` mục 6 (đổi ngôn ngữ → Áp dụng; font tiếng Nhật; chữ không bị cắt).

### 5. Nợ kỹ thuật & Bước kế tiếp (Technical Debt & Next Action)
- Bản dịch tiếng Nhật do Claude soạn — cần người dùng duyệt `ja.json`.
- Font tiếng Nhật đặt qua tài nguyên `ContentControlThemeFontFamily` của Fluent theme — cần kiểm chứng bằng mắt; nếu không ăn, chữ Nhật vẫn hiện nhờ font dự phòng của hệ thống.
- Cập nhật chữ tức thì trong XAML dựa vào `IProvideValueTarget` của trình biên dịch XAML Avalonia — cần kiểm chứng; nếu không cập nhật, chữ đổi khi mở lại cửa sổ.
- Màn hình Thông tin: dòng "Tab / Shift + Tab chuyển công cụ" cũ không đúng với code (không có phím Tab) — đã thay bằng danh sách chữ cái công cụ.
- Lỗi đóng gói `wappublish`: vẫn dùng cách vá trong `.fsproj` (xem 11_12 mục 3).
