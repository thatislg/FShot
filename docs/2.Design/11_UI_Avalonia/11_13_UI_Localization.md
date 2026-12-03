# 11.13 — Đa ngôn ngữ cho toàn bộ giao diện (vi / en / ja)

> Mở rộng phần đa ngôn ngữ của tooltip (`11_12`, mục 2) ra toàn bộ giao diện: cửa sổ Cài đặt, Trình phóng nhanh, Thông tin, menu khay, thông báo, menu chuột phải của cửa sổ ghim…
> **Nguyên tắc tài liệu:** mô tả thiết kế và quyết định — không dùng mã nguồn.

- **Mã tài liệu:** `11_13_UI_Localization.md`
- **Thư mục:** `docs/2.Design/11_UI_Avalonia/`
- **Liên quan:** `11_12_ShortcutTable_And_Localization.md` (bảng `UiText`), `11_06_ConfigWindow.md`
- **Trạng thái:** Đã chốt ngày 2026-12-03 — Q1 = (a) đổi ngay khi Áp dụng, Q2 = (b) file JSON mỗi ngôn ngữ, Q3 = (c) `--help` theo ngôn ngữ cài đặt.
- **Triển khai:** 2026-12-03 — report `docs/099.Report/20261203_1400_UI_Localization.md`. Bản dịch: `src/FShot.UI/Localization/{vi,en,ja}.json` (170 khoá).

---

## 1. Hiện trạng (đã đếm trong mã nguồn ngày 2026-12-03)

| Khu vực | File | Số chữ hiển thị (ước) |
| :--- | :--- | :---: |
| Cửa sổ Cài đặt | `SettingsWindow.axaml` + `.axaml.fs` | ~55 |
| Thông tin & Phím tắt | `AboutWindow.axaml` | 12 |
| Mẫu tên tệp | `FileNameEditor.axaml` + `.axaml.fs` | 11 |
| Trình phóng nhanh | `LauncherWindow.axaml` + `.axaml.fs` | 17 |
| Thông báo | `NotificationWindow.axaml` + `.axaml.fs` | 8 |
| Cửa sổ ghim (menu chuột phải) | `PinWindow.axaml.fs` | 6 |
| Chọn màu | `ColorSelector.axaml` | 2 |
| Menu khay | `TrayIcon.fs` (đã có kiểu `TrayMenuText` chờ sẵn) | 9 |
| Thông báo lỗi hiển thị cho người dùng | `Program.fs`, `ConfigRuntime.fs`, `ConfigStore.fs` | ~10 |
| Tooltip toolbar | đã xong ở `11_12` | 20 |
| **Tổng** | | **~150** |

Ngoài phạm vi: log (`FShotLog`), thông báo lỗi nội bộ của `FShot.Core` (không hiện cho người dùng), trợ giúp dòng lệnh `--help` (xem mục 7, Q3).

---

## 2. Bảng chữ

- Mở rộng bảng `UiText` hiện có (vi / en / ja), chia khoá theo khu vực: `settings.*`, `about.*`, `launcher.*`, `tray.*`, `notify.*`, `pin.*`, `fileName.*`, `color.*`, `toolbar.*` (đã có).
- Tên ngôn ngữ trong ô chọn luôn hiển thị bằng **chính ngôn ngữ đó** ("Tiếng Việt", "English", "日本語") để người dùng chọn nhầm vẫn tìm được đường về. Riêng "Tự động" được dịch.
- Chữ có tham số (ví dụ "Màn hình {0}: {1}", "Đã lưu ảnh vào {0}") dùng chỗ giữ chỗ đánh số, vì thứ tự từ khác nhau giữa tiếng Việt, Anh và Nhật.
- Tên phím (`Ctrl`, `Shift`, `Esc`, `Enter`) và tên sản phẩm "F-Shot" không dịch.
- Chỗ lưu: xem Q2 ở mục 7.

---

## 3. Cách gắn chữ vào giao diện

### 3.1. Trong file `.axaml`

- Viết một **markup extension** nhỏ (gọi tạm `Tr`), dùng trong XAML dạng "lấy chữ theo khoá": thay `Text="Cài đặt F-Shot"` bằng `Text="{l:Tr settings.title}"`.
- `Tr` không trả về chuỗi cố định mà trả về **binding** tới một đối tượng `Localizer` dùng chung. Khi ngôn ngữ đổi, `Localizer` báo "toàn bộ chữ đã đổi" và mọi chữ đang hiển thị tự cập nhật — không cần đóng mở lại cửa sổ (nếu chốt Q1 = đổi ngay).
- Chữ không cần dịch (`#RRGGBB`, mẫu `fshot_%Y-%m-%d…`, `F-Shot`) giữ nguyên.

### 3.2. Trong code F#

- Chữ đặt từ code (ô chọn trong Cài đặt, mục Trình phóng nhanh, menu cửa sổ ghim, thông báo) gọi hàm tra chữ của `Localizer` tại thời điểm tạo.
- Cửa sổ có chữ đặt từ code (Cài đặt, Trình phóng nhanh) đăng ký nghe "ngôn ngữ đã đổi" để đặt lại các chữ đó.

### 3.3. Menu khay

- `TrayIconService` đã nhận sẵn `TrayMenuText`. Tầng UI dựng `TrayMenuText` từ bảng chữ rồi truyền vào; khi ngôn ngữ đổi thì gọi `RefreshMenu` với chữ mới. Tầng `Platform.Win32` **không** cần biết đến bảng chữ.

### 3.4. Thông báo lỗi từ tầng Platform

- `ConfigStore` hiện trả về chuỗi lỗi tiếng Việt. Đổi sang trả về **loại lỗi** (không đọc được / JSON sai / không ghi được + đường dẫn); tầng UI dịch thành câu hiển thị.

---

## 4. Ngôn ngữ hiện hành và lúc đổi

- `Localizer` giữ ngôn ngữ hiện hành, tính bằng `UiText.resolveLanguage` từ cấu hình `UiLanguage` (giống tooltip).
- Đặt ngôn ngữ lúc app khởi động; đặt lại khi người dùng bấm **Áp dụng / Lưu** trong Cài đặt.
- Tooltip toolbar chuyển sang đọc ngôn ngữ từ `Localizer` cho thống nhất.

---

## 5. Font và bố cục

- **Font:** app đang dùng Inter (không có chữ Nhật). Khi ngôn ngữ là `ja`, đặt font toàn app ưu tiên `Yu Gothic UI` → `Meiryo UI`, sau đó mới tới Inter; `vi` / `en` giữ Inter.
- **Độ dài chữ:** tiếng Anh thường dài hơn tiếng Việt khoảng 10–30%; tiếng Nhật ngắn hơn nhưng cao hơn. Rà các chỗ có chiều rộng cố định (cửa sổ Cài đặt rộng 720, nhãn cột trái), cho nhãn tự xuống dòng thay vì bị cắt.
- **Kiểm tra bằng mắt:** chụp cửa sổ Cài đặt, Trình phóng nhanh, Thông tin ở cả 3 ngôn ngữ.

---

## 6. Kiểm thử

| Mã | Nội dung |
| :--- | :--- |
| UT-L10N-01 | (đã có) Mọi khoá có đủ vi / en / ja. |
| UT-L10N-04 | Quét mọi file `.axaml`: mọi khoá dùng trong `{l:Tr …}` đều tồn tại trong bảng. |
| UT-L10N-05 | Quét mọi file `.axaml`: không còn thuộc tính `Text` / `Content` / `Header` / `Title` / `ToolTip.Tip` chứa chữ tiếng Việt viết thẳng (trừ danh sách ngoại lệ). |
| UT-L10N-06 | Chữ có tham số: số chỗ giữ chỗ `{0}`, `{1}` giống nhau ở cả 3 ngôn ngữ. |
| UT-L10N-07 | Đổi ngôn ngữ trên `Localizer` thì chữ trả về qua binding đổi theo. |
| Tay | Đổi ngôn ngữ trong Cài đặt → Áp dụng: Cài đặt, menu khay, tooltip, thông báo đổi theo; chữ Nhật hiển thị đúng font; không chữ nào bị cắt. |

---

## 7. Câu hỏi cần chốt

| # | Câu hỏi | Lựa chọn | Đề xuất |
| :--- | :--- | :--- | :--- |
| Q1 | Đổi ngôn ngữ thì giao diện đổi khi nào? | (a) Ngay khi bấm Áp dụng, kể cả cửa sổ đang mở · (b) Lần mở cửa sổ sau · (c) Sau khi khởi động lại app | **(a)** — dùng binding nên chi phí thấp |
| Q2 | Bản dịch lưu ở đâu? | (a) Trong code F# như hiện tại · (b) File JSON riêng cho từng ngôn ngữ (`vi.json`, `en.json`, `ja.json`) nhúng vào app | Xem ưu nhược dưới |
| Q3 | Trợ giúp dòng lệnh `--help` | (a) Giữ nguyên tiếng Việt · (b) Chuyển sang tiếng Anh (thói quen chung của CLI) · (c) Theo ngôn ngữ cài đặt | **(b)** hoặc để ngoài phạm vi lần này |

**Q2 — ưu nhược:**
- **(a) F#:** sai tên khoá bị bắt lúc biên dịch (với chữ trong code), không cần đọc file lúc chạy; nhưng người duyệt bản dịch phải mở file code.
- **(b) JSON:** mỗi ngôn ngữ một file, gửi cho người khác duyệt/dịch dễ (ví dụ nhờ đồng nghiệp Nhật xem `ja.json`); thêm ngôn ngữ mới không cần biên dịch lại phần code. Đổi lại phải đọc file lúc khởi động, và kiểm tra khoá dựa hoàn toàn vào test (UT-L10N-04).

---

## 8. Kế hoạch triển khai

1. `Localizer` + markup extension `Tr` + test UT-L10N-07. Đặt ngôn ngữ lúc khởi động và khi Áp dụng.
2. Chuyển bảng chữ sang hình thức đã chốt ở Q2; thêm khoá cho từng khu vực.
3. Chuyển từng cửa sổ: Thông tin → Trình phóng nhanh → Thông báo → Cửa sổ ghim → Chọn màu / Mẫu tên tệp → Cài đặt.
4. Menu khay (`TrayMenuText` từ bảng chữ + làm mới khi đổi ngôn ngữ).
5. Lỗi cấu hình: `ConfigStore` trả loại lỗi, UI dịch.
6. Font theo ngôn ngữ; rà bố cục.
7. Test quét `.axaml` (UT-L10N-04/05/06); người dùng duyệt bản `ja`; report.
