# 11.12 — Bảng phím tắt dùng chung, Bản dịch tooltip (en/ja) & Hướng sửa gốc lỗi đóng gói

> Tiếp nối `11_11_ToolbarHoverAndShortcutHint.md`, xử lý ba mục nợ kỹ thuật ghi trong report `20261203_1130_UI_Toolbar_Hover_Tooltip.md`.
> **Nguyên tắc tài liệu:** mô tả thiết kế, quyết định và luồng xử lý — không dùng mã nguồn.

- **Mã tài liệu:** `11_12_ShortcutTable_And_Localization.md`
- **Thư mục:** `docs/2.Design/11_UI_Avalonia/`
- **Tài liệu liên quan:** `11_05_InputHandling.md` (mục 3.2), `11_11_ToolbarHoverAndShortcutHint.md` (mục 6.2, 6.6, 6.7)
- **Trạng thái:** Mục 1 và 2 triển khai ngày 2026-12-03. Mục 3 là điều tra + đề xuất, **chưa triển khai** (cần thử trên Windows).

---

## 1. Bảng phím tắt dùng chung

### 1.1. Vấn đề

Phím tắt đang được khai báo ở **hai nơi**: hàm xử lý phím của `CaptureCanvas` (quyết định phím làm gì) và bảng hiển thị trong tooltip (`ToolbarInteraction.shortcutLabel`). Test hiện chỉ kiểm tra bảng hiển thị đủ và không trùng, **không** bảo đảm hai nơi khớp nhau. Sửa phím ở một chỗ mà quên chỗ kia thì tooltip sẽ nói sai.

### 1.2. Thiết kế

- Một **bảng gán phím** duy nhất trong `ToolbarInteraction`: mỗi nút toolbar → danh sách tổ hợp phím (phím vật lý + có Ctrl hay không + có Shift hay không). Tổ hợp **đầu tiên** là tổ hợp hiển thị trong tooltip; các tổ hợp sau là phím phụ.
- Tooltip lấy chữ hiển thị bằng cách **định dạng** tổ hợp đầu tiên (`Ctrl+Shift+Z`, `Esc`, `P`...).
- Hàm xử lý phím hỏi bảng: "tổ hợp này thuộc nút nào?" rồi gửi đúng sự kiện mà nút đó tương ứng.
- Một hàm thuần ánh xạ **nút → sự kiện của OverlayState**, giữ nguyên các sự kiện đang dùng:

| Nút | Tổ hợp (đầu tiên = hiển thị) | Sự kiện gửi đi |
| :--- | :--- | :--- |
| Chọn vùng … Biểu tượng (12 công cụ) | `S P L A R C M T B I N G` | `SelectTool <công cụ>` |
| Hoàn tác | `Ctrl+Z` | `Undo` |
| Làm lại | `Ctrl+Shift+Z`, `Ctrl+Y` | `Redo` |
| Sao chép | `Ctrl+C`, `Enter` | `Copy` |
| Lưu | `Ctrl+S` | `Save` |
| Ghim | `Ctrl+P` | `ToolbarAction PinAction` |
| Hủy vùng chọn | `Esc` | **Không gửi từ bảng** — `Esc` vẫn đi đường cũ (đóng ô gõ chữ / huỷ theo trạng thái trong OverlayState). Bảng chỉ dùng để hiển thị. |

Các phím **không thuộc toolbar** (`Ctrl+A`, `Ctrl+O`, `PageUp/PageDown/Home/End`, `Delete/Backspace`, phím số, Ctrl/Shift giữ) giữ nguyên trong hàm xử lý phím.

### 1.3. Quy tắc so khớp

1. Phím vật lý phải trùng.
2. Trạng thái **Ctrl phải trùng đúng**: tổ hợp không có Ctrl chỉ khớp khi không giữ Ctrl, và ngược lại.
3. **Shift:** tổ hợp có Shift chỉ khớp khi đang giữ Shift; tổ hợp không có Shift khớp bất kể Shift (để `Shift+P` vẫn là Bút chì như cũ).
4. Nếu nhiều tổ hợp cùng khớp, ưu tiên tổ hợp **có Shift** (cụ thể hơn) — để `Ctrl+Shift+Z` là Làm lại chứ không phải Hoàn tác.
5. Alt không được xét (giữ như cũ).

### 1.4. Thay đổi hành vi (quyết định)

Trước đây các chữ cái công cụ khớp **bất kể Ctrl**, nên `Ctrl+L`, `Ctrl+R`, `Ctrl+M`… vô tình cũng chuyển công cụ. Theo quy tắc 2, các tổ hợp này **không còn chuyển công cụ** mà đi tiếp vào nhánh phím chung của OverlayState (hiện không làm gì). Lý do: Ctrl+chữ nên dành cho thao tác (Copy, Save, Ghim…), tránh bấm nhầm. Không có phím tắt nào được tài liệu hoá bị mất.

### 1.5. Kiểm thử

| Mã | Nội dung |
| :--- | :--- |
| UT-KEY-01 | Chữ hiển thị trong tooltip của mọi nút **giữ nguyên** như bảng 11_11 mục 6.2. |
| UT-KEY-02 | `P` → Bút chì, `Shift+P` → Bút chì, `Ctrl+P` → Ghim, `Ctrl+L` → không khớp. |
| UT-KEY-03 | `Ctrl+Z` → Hoàn tác, `Ctrl+Shift+Z` → Làm lại, `Ctrl+Y` → Làm lại, `Enter` → Sao chép. |
| UT-KEY-04 | `Esc` không khớp để gửi sự kiện (vẫn đi đường huỷ cũ). |
| UT-KEY-05 | Không có hai nút dùng chung một tổ hợp phím. |
| UT-KEY-06 | Nút → sự kiện: công cụ → `SelectTool`, Copy → `Copy`, Ghim → `ToolbarAction PinAction`, Hủy → không có. |

---

## 2. Bản dịch tooltip tiếng Anh và tiếng Nhật

### 2.1. Nội dung

Điền cột **en** và **ja** cho toàn bộ khoá trong `UiText` (bản dịch do Claude soạn — **cần người dùng duyệt lại cột ja**):

| Khoá | vi | en | ja |
| :--- | :--- | :--- | :--- |
| `toolbar.tool.selection` | Chọn vùng | Select area | 範囲選択 |
| `toolbar.tool.pencil` | Bút chì | Pencil | 鉛筆 |
| `toolbar.tool.line` | Đường thẳng | Line | 直線 |
| `toolbar.tool.arrow` | Mũi tên | Arrow | 矢印 |
| `toolbar.tool.rectangle` | Hình chữ nhật | Rectangle | 四角形 |
| `toolbar.tool.circle` | Hình tròn | Circle | 円 |
| `toolbar.tool.marker` | Bút dạ quang | Marker | マーカー |
| `toolbar.tool.text` | Văn bản | Text | テキスト |
| `toolbar.tool.pixelate` | Làm mờ | Pixelate | モザイク |
| `toolbar.tool.invert` | Đảo màu | Invert colors | 色反転 |
| `toolbar.tool.circleCounter` | Đánh số | Counter | 番号 |
| `toolbar.tool.icon` | Biểu tượng | Icon | アイコン |
| `toolbar.action.undo` | Hoàn tác | Undo | 元に戻す |
| `toolbar.action.redo` | Làm lại | Redo | やり直し |
| `toolbar.action.copy` | Sao chép | Copy | コピー |
| `toolbar.action.save` | Lưu | Save | 保存 |
| `toolbar.action.pin` | Ghim lên màn hình | Pin to screen | 画面にピン留め |
| `toolbar.action.cancel` | Hủy vùng chọn | Cancel selection | 選択を解除 |
| `toolbar.hint.nothingToUndo` | chưa có gì để hoàn tác | nothing to undo | 元に戻す操作はありません |
| `toolbar.hint.nothingToRedo` | chưa có gì để làm lại | nothing to redo | やり直す操作はありません |

### 2.2. Chọn ngôn ngữ

- Ô chọn ngôn ngữ trong Cài đặt thêm mục **日本語** (`ja`).
- `auto`: Nhật → ja, Việt → vi, Anh → en, **ngôn ngữ khác → en** (trước đây tạm là vi vì chưa có bản tiếng Anh).
- Phạm vi: chỉ tooltip toolbar. Cửa sổ Cài đặt, thông báo, menu khay vẫn tiếng Việt (ngoài phạm vi).

### 2.3. Kiểm thử

| Mã | Nội dung |
| :--- | :--- |
| UT-L10N-01 | Mọi khoá có đủ cả vi, en, ja. |
| UT-L10N-02 | Hàm tra chuỗi trên một bảng thử thiếu bản dịch vẫn lùi về tiếng Việt, khoá lạ trả về chính khoá. |
| UT-L10N-03 | `auto` + `fr-FR` → en. |

---

## 3. Hướng sửa gốc lỗi đóng gói `wappublish` (chưa triển khai)

### 3.1. Hiện trạng

- Khi đóng gói, `FShot.Packaging.wapproj` publish `FShot.UI` với `MSBuildProjectExtensionsPath = obj\wappublish\<rid>\`, nhưng **không chạy restore** cho đường dẫn đó (trên máy chỉ có `wappublish\win-x86`, thiếu `win-x64`).
- Đang vá trong `FShot.UI.fsproj`: trỏ `ProjectAssetsFile` và nạp bù `nuget.g.props/targets` từ `obj\` khi thiếu; có target chặn build nếu Avalonia build tasks không được nạp. Cách vá **chạy được** (đã kiểm chứng bằng bản MSIX 0.1.1.0) nhưng dựa vào việc `obj\` của lần restore thường có đủ mọi RID.

### 3.2. Phương án sửa gốc (đề xuất, cần thử)

| # | Phương án | Ưu | Nhược / rủi ro |
| :--- | :--- | :--- | :--- |
| A | Thêm target vào `.wapproj`, chạy trước khi build: gọi Restore cho `FShot.UI` với đúng `MSBuildProjectExtensionsPath` của `wappublish\win-<platform>\` | Sửa đúng chỗ thiếu; bỏ được phần vá trong `.fsproj` | Gọi Restore bên trong build cần ép đánh giá lại project (`MSBuildRestoreSessionId`); phải thử trên Visual Studio thật |
| B | Bỏ `.wapproj`, đóng gói bằng `dotnet publish` + `makeappx`/`signtool` (script) | Kiểm soát hoàn toàn, chạy được trên CI | Mất tiện ích "Create App Packages" của Visual Studio; phải tự viết bước ký và bundle |
| C | Giữ cách vá hiện tại, thêm bước kiểm tra sau đóng gói (giải nén `.msix`, kiểm tra `FShot.UI.dll` có XAML đã biên dịch) | Rẻ, an toàn | Không sửa gốc |

**Đề xuất:** làm **C** ngay khi chuẩn bị lên Store (thêm vào checklist `03_32`), thử **A** khi có thời gian ngồi trên Visual Studio; chỉ chuyển sang **B** nếu cần CI.
