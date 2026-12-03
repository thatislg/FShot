# Báo cáo thực thi tác vụ: Phản hồi hover, con trỏ và tooltip phím tắt cho Toolbar

- **File Name:** `20261203_1130_UI_Toolbar_Hover_Tooltip.md`
- **Thời gian hoàn thành:** 2026-12-03 11:30 (JST)
- **Người thực hiện:** Claude (Opus 5.5)
- **Trạng thái:** Completed
- **Trace SRS / Architecture:**
  - SRS Items: `FR-TB-08`, `FR-TB-09` (mới), `FR-TB-03`, `FR-TB-06`
  - Thiết kế: `docs/2.Design/11_UI_Avalonia/11_11_ToolbarHoverAndShortcutHint.md`
  - Layer thực thi: `FShot.Core` (nhỏ) | `FShot.Platform.Win32` (nhỏ) | `FShot.UI` | `FShot.Core.Tests` | `FShot.UI.Tests`

---

### 1. Tóm tắt công việc (Summary)
- Sửa lỗi con trỏ vẫn là dấu `+` khi đưa chuột ra toolbar: nút bấm được → bàn tay, nút tắt / nền toolbar → mũi tên; thả chuột trên nút không còn bị trả về `+`.
- Nút sáng lên khi hover, sáng hơn khi nhấn; icon phóng 24 → 28px (nhấn 26px) có chuyển động; nút tắt không phản hồi.
- Màu toolbar không còn cố định: suy ra từ `UiColor` / `ContrastUiColor` trong Cài đặt (trước đây màu Active ghi cứng `#38BDF8`).
- Tooltip "Tên công cụ [phím]" sau ~450 ms, chế độ warm khi lướt dọc toolbar, đặt về phía xa vùng chọn, tự lật/kẹp trong màn hình; nút tắt có ghi chú.
- Thêm phím tắt: `N` (Đánh số), `G` (Biểu tượng), `Ctrl+P` (Ghim).
- Bảng chữ đa ngôn ngữ `UiText` (đã có tiếng Việt, chuẩn bị cột en/ja); `ConfigSnapshot` mang thêm `UiLanguage`.
- Sửa lỗi đóng gói MSIX có từ trước: app không khởi động với lỗi `No precompiled XAML found for FShot.UI.App`.

### 2. Chi tiết thay đổi mã nguồn (File Changes)
- `src/FShot.UI/Localization/UiText.fs` (mới): bảng chữ vi/en/ja, `resolveLanguage`, `get` (lùi về tiếng Việt khi chưa dịch).
- `src/FShot.UI/SkiaCanvas/ToolbarInteraction.fs` (mới): `ToolbarItem`, bảng phím tắt hiển thị, khoá tên, ghi chú nút tắt, `decideCursor` (hàm thuần).
- `src/FShot.UI/SkiaCanvas/ToolbarVisuals.fs` (mới): `derivePalette` (suy màu + quy tắc phòng vệ độ tương phản), hằng số và hàm chuyển động phóng icon, thông số tooltip.
- `src/FShot.UI/SkiaCanvas/CaptureCanvas.axaml.fs`:
  - Module `Toolbar`: `hitIndex`, `indexOf`, `itemAt`, `tooltipOrigin`; `draw` nhận bảng màu, nút hover/nhấn, hệ số phóng; bỏ log vẽ icon mỗi frame.
  - `CaptureCanvas`: gộp tính con trỏ vào `UpdateCursor` (cache Cursor), trạng thái hover/nhấn, bộ hẹn giờ khung hình tự dừng, tooltip (hẹn giờ + vẽ), `OnPointerExited`, phím `N`/`G`/`Ctrl+P`.
- `src/FShot.UI/Program.fs`: bắt lỗi chưa xử lý ngay đầu `main` và quanh khởi động Avalonia (trước đây lỗi lúc dựng App không để lại log).
- `src/FShot.UI/FShot.UI.fsproj`: thêm file mới; dùng `Sdk.props`/`Sdk.targets` tường minh; nạp bù `nuget.g.props/targets` từ `obj\` khi đóng gói qua `wappublish`; target chặn build nếu Avalonia build tasks không được nạp.
- `src/FShot.Core/Domain/Config.fs`: `ConfigSnapshot.UiLanguage` (+ `ToSnapshot` / `FromSnapshot`).
- `src/FShot.Platform.Win32/Config/FlameshotConfigMigrator.fs`: nhận `ja` / `ja_jp`.
- `tests/FShot.UI.Tests/ToolbarInteractionTests.fs`, `ToolbarVisualsTests.fs` (mới): UT-TBH-01 → 11.
- `tests/FShot.Core.Tests/Domain/ConfigTests.fs`: cập nhật literal `ConfigSnapshot`, thêm test `UiLanguage`.
- Tài liệu: `11_11` (mới), `11_05`, `12_01`, `12_02`, `12_04`, `003_SRS.md`.

### 3. Đánh giá tác động kiến trúc (Architectural Check)
- [x] **Domain Purity:** Hover / nhấn / tooltip là trạng thái hiển thị, giữ trong `CaptureCanvas`, không đưa vào `OverlayState`. Core chỉ thêm một trường cấu hình.
- [x] **Resource Management:** Cursor tạo một lần và dùng lại; bộ hẹn giờ khung hình chỉ chạy khi có chuyển động và tự dừng.
- [x] **Contract Integrity:** `Toolbar.draw` đổi chữ ký (chỉ dùng nội bộ `CaptureCanvas`). `ConfigSnapshot` thêm trường — mọi chỗ tạo literal đã cập nhật.

### 4. Kết quả kiểm thử & Nghiệm thu (Acceptance & Verification)
- **Build Status:** Pass (người dùng build trên Windows, bản MSIX Release).
- **Unit Tests:** Bổ sung UT-TBH-01 → 11; người dùng chạy trên máy Windows.
- **Manual Verification:**
  - [x] Con trỏ bàn tay / mũi tên trên toolbar
  - [x] Nút sáng + phóng icon khi hover, tooltip hiện đúng
  - [x] App khởi động được sau khi cài MSIX

### 5. Nợ kỹ thuật & Bước kế tiếp (Technical Debt & Next Action)
- Hàm xử lý phím (`OnKeyDown`) vẫn ghi cứng phím; bảng tooltip là bản sao có test đối chiếu số lượng/trùng lặp, chưa đối chiếu nội dung. Hướng tiếp: cho `OnKeyDown` đọc chung bảng, tiến tới phím tắt tuỳ chỉnh.
- Chưa có bản dịch en/ja; ô chọn ngôn ngữ trong Cài đặt chưa có mục tiếng Nhật.
- Tuỳ chọn tắt hiệu ứng theo cài đặt Windows (giảm chuyển động) chưa làm.
- Đóng gói: thư mục `obj\wappublish\win-x64` không được restore là gốc lỗi; phần nạp bù trong `.fsproj` là cách vá. Nên tìm cách cho wapproj restore đúng RID.
