# 11.11 — Phản hồi khi rê chuột trên Toolbar: Con trỏ, Trạng thái Hover & Gợi ý phím tắt

> Tài liệu thiết kế cải thiện tương tác của thanh công cụ (toolbar) trên Overlay chụp màn hình: đổi con trỏ chuột đúng ngữ cảnh, làm sáng nút khi rê chuột qua, và hiển thị gợi ý nhỏ (tooltip) gồm tên công cụ + phím tắt.
> **Nguyên tắc tài liệu:** Mô tả bằng ngôn ngữ thiết kế, luồng sự kiện và quy tắc hiển thị — **không dùng mã nguồn (code)**.

- **Mã tài liệu:** `11_11_ToolbarHoverAndShortcutHint.md`
- **Thư mục:** `docs/2.Design/11_UI_Avalonia/`
- **Tài liệu liên quan:**
  - [11_04_RenderControl.md](file:///d:/Kojin/FShot/docs/2.Design/11_UI_Avalonia/11_04_RenderControl.md)
  - [11_05_InputHandling.md](file:///d:/Kojin/FShot/docs/2.Design/11_UI_Avalonia/11_05_InputHandling.md)
  - [12_01_DesignTokens.md](file:///d:/Kojin/FShot/docs/2.Design/12_UIUX_Mock_Penpot/12_01_DesignTokens.md)
  - [12_02_CommonComponents.md](file:///d:/Kojin/FShot/docs/2.Design/12_UIUX_Mock_Penpot/12_02_CommonComponents.md) (component `ToolButton`, `TooltipHint`)
  - [12_04_ToolbarLayout.md](file:///d:/Kojin/FShot/docs/2.Design/12_UIUX_Mock_Penpot/12_04_ToolbarLayout.md) (mục 5.2 Hover, mục 8 Phím tắt)
- **Yêu cầu liên quan:** `FR-TB-01`, `FR-TB-03`, `FR-TB-07`. Đề xuất bổ sung vào SRS: `FR-TB-08` (phản hồi hover + con trỏ trên toolbar), `FR-TB-09` (tooltip gợi ý phím tắt).
- **File mã nguồn bị ảnh hưởng (dự kiến):** `src/FShot.UI/SkiaCanvas/CaptureCanvas.axaml.fs` (module `Toolbar` và lớp `CaptureCanvas`). Thay đổi nhỏ ở `FShot.Core`: thêm ngôn ngữ giao diện vào `ConfigSnapshot` (mục 6.7).
- **Trạng thái:** Đã triển khai ngày 2026-12-03 (bước 1–8 mục 11). Report: `docs/099.Report/20261203_1130_UI_Toolbar_Hover_Tooltip.md`.

---

## 1. Bối cảnh & Hiện tượng

Khi đã chọn xong vùng chụp và đưa chuột ra thanh công cụ:

1. **Con trỏ vẫn là dấu `+` (Cross)** trên toàn bộ toolbar, giống như đang ở vùng ngoài vùng chọn. Người dùng không có cảm giác "đây là nút bấm được".
2. **Nút không có phản ứng gì khi rê chuột qua.** Chỉ khi click thì nút mới đổi sang trạng thái Active. Click vẫn hoạt động đúng.
3. **Không có cách nào biết phím tắt** của từng công cụ ngoài việc đọc tài liệu, trong khi ứng dụng đã hỗ trợ khá nhiều phím (P, L, A, R, C, M, T, B, I, S, Ctrl+Z…).

### 1.1. Nguyên nhân (đã đọc mã nguồn)

| # | Hiện tượng | Nguyên nhân trong mã hiện tại |
| :--- | :--- | :--- |
| N1 | Con trỏ luôn là `+` trên toolbar | Hàm xử lý di chuyển chuột chỉ xét trạng thái vùng chọn (handle / trong vùng / ngoài vùng). Toolbar nằm **ngoài** vùng chọn nên luôn rơi vào nhánh "ngoài vùng → Cross". Không có bước kiểm tra "chuột đang nằm trên toolbar". |
| N2 | Thả chuột sau khi click nút, con trỏ lại thành `+` | Hàm xử lý thả chuột tự tính lại con trỏ theo cùng logic trên (lặp lại, độc lập), cũng không biết đến toolbar. |
| N3 | Không có trạng thái hover | Toolbar không phải control Avalonia mà được **vẽ tay** lên canvas. Hàm vẽ toolbar chỉ nhận "công cụ đang active" và "có Undo/Redo không", không có thông tin "nút nào đang được rê chuột". |
| N4 | Không có tooltip | Vì toolbar vẽ tay nên cũng không có cơ chế ToolTip sẵn của Avalonia. Bảng phím tắt hiện chỉ nằm cứng trong hàm xử lý phím, không có nơi nào khác để tra cứu. |

Ghi chú phụ: toolbar hiện đang dùng **mã màu cứng** cho trạng thái Active (`#38BDF8`, viền `#1D4ED8`, icon trắng) — trùng với giá trị mặc định của `UiColor` nên trông như "theo theme", nhưng khi người dùng đổi màu trong Cài đặt thì **chỉ viền vùng chọn đổi màu, toolbar thì không**. Tài liệu token (`12_01`, `12_02`, `12_04`) cũng đang ghi mã màu cố định và không thống nhất với nhau. Thiết kế này **không dùng mã màu cố định** cho các trạng thái tương tác, mà tính từ màu người dùng chọn (mục 5.1).

---

## 2. Mục tiêu & Phạm vi

### 2.1. Mục tiêu

- **G1 — Con trỏ đúng ngữ cảnh:** rê vào toolbar thì con trỏ đổi khỏi dấu `+`.
- **G2 — Nút sáng lên khi hover:** người dùng thấy rõ nút nào sẽ được kích hoạt nếu click.
- **G3 — Gợi ý phím tắt:** dừng chuột trên nút một chút thì hiện hint nhỏ "Tên công cụ + phím tắt", giúp người dùng dần chuyển sang dùng bàn phím.
- **G4 — Không làm chậm Overlay:** không vẽ lại toàn bộ canvas mỗi lần chuột nhích nếu không có gì thay đổi.
- **G5 — Icon phóng to khi hover:** icon "nảy" lên nhẹ khi rê chuột qua, tạo cảm giác nút sống động (mục 5.3).
- **G6 — Đủ phím tắt cho mọi nút:** bổ sung phím tắt cho Đánh số, Biểu tượng, Ghim để tooltip nút nào cũng có phím (mục 6.6).

### 2.2. Ngoài phạm vi

- Không đổi bố cục, kích thước, thứ tự nút của toolbar.
- Không làm tính năng tự cấu hình phím tắt.
- Không chuyển toolbar sang control Avalonia thật (vẫn vẽ tay).
- Không đổi phím tắt đang có (chỉ thêm 3 phím mới ở mục 6.6).

---

## 3. Mô hình trạng thái Hover (thuộc tầng UI, không thuộc Core)

Hover là trạng thái **thuần hiển thị**, không ảnh hưởng nghiệp vụ, không cần Undo/Redo, không cần test ở tầng Core. Vì vậy nó được giữ **cục bộ trong `CaptureCanvas`**, không đưa vào `OverlayState`.

### 3.1. Dữ liệu cần giữ

| Tên (khái niệm) | Ý nghĩa |
| :--- | :--- |
| Nút đang hover | Chỉ số nút trên toolbar (0..17) hoặc "không có". |
| Nút đang nhấn | Chỉ số nút mà chuột trái đã nhấn xuống nhưng chưa thả (dùng cho hiệu ứng Pressed, tuỳ chọn). |
| Trạng thái tooltip | `Ẩn` / `Đang chờ hiện` / `Đang hiện` cho nút nào. |
| Bộ đếm thế hệ tooltip | Giống cơ chế `sizeIndicatorGeneration` đang có: mỗi lần đổi nút hover thì tăng lên, timer cũ hết hạn sẽ tự bỏ qua. |
| Mốc "toolbar vừa được dùng" | Thời điểm tooltip cuối cùng bị ẩn, để quyết định hiện tooltip tiếp theo ngay lập tức hay phải chờ (xem 6.3). |

### 3.2. Sơ đồ trạng thái của một lần rê chuột

```
                  chuột vào vùng nút (không kéo)
   [Không hover] ───────────────────────────────▶ [Hover, chờ tooltip]
        ▲                                              │ hết 450 ms
        │ chuột rời nút / rời toolbar /                ▼
        │ bắt đầu kéo / nhấn phím / lăn chuột    [Hover, tooltip hiện]
        │◀─────────────────────────────────────────────┤
        │                                              │ nhấn chuột trái
        │                                              ▼
        │                                       [Pressed, tooltip ẩn]
        │          thả chuột trên cùng nút → kích hoạt │
        └──────────── (vẫn Hover, tooltip không hiện lại cho tới khi đổi nút)
```

### 3.3. Quy tắc cập nhật

1. Mỗi lần chuột di chuyển, canvas tính **nút dưới chuột** bằng chính hàm hit-test đang dùng cho click (một nguồn sự thật duy nhất → hover và click không bao giờ lệch nhau).
2. **Chỉ khi** nút dưới chuột khác với nút đang hover thì mới cập nhật trạng thái và yêu cầu vẽ lại. Chuột nhích bên trong cùng một nút → không làm gì (đáp ứng G4).
3. **Khi đang kéo** (đang quét vùng chọn, đang di chuyển / co giãn vùng chọn, đang vẽ chú thích, đang kéo chú thích) → **bỏ qua hover hoàn toàn**: không sáng nút, không tooltip, không đổi con trỏ sang kiểu toolbar. Lý do: chuột chỉ "đi ngang" toolbar trong lúc kéo, không có ý định bấm nút.
4. Chuột rời khỏi canvas (sự kiện PointerExited — hiện chưa xử lý) → xoá hover, ẩn tooltip.
5. Khi toolbar bị ẩn (vùng chọn bị huỷ, đang ở trạng thái Idle / Selecting) → xoá hover.
6. Khi vị trí toolbar thay đổi (người dùng co giãn / di chuyển vùng chọn, toolbar nhảy chỗ) → xoá hover; lần di chuyển chuột tiếp theo sẽ tính lại.

---

## 4. Con trỏ chuột

### 4.1. Bảng quyết định con trỏ

Thứ tự ưu tiên từ trên xuống, dòng nào khớp trước thì dùng:

| Ưu tiên | Điều kiện | Con trỏ |
| :---: | :--- | :--- |
| 1 | Đang kéo (Selecting / Moving / Resizing / vẽ / kéo chú thích) | Giữ nguyên logic hiện tại (Cross / SizeAll / mũi tên co giãn). |
| 2 | Chuột nằm trên **nút đang bật** của toolbar | **Hand** (bàn tay) |
| 3 | Chuột nằm trên nút **đang tắt** (Undo/Redo không khả dụng) | **Arrow** (mũi tên) |
| 4 | Chuột nằm trên nền / khe hở / separator của toolbar | **Arrow** |
| 5 | Các trường hợp còn lại | Giữ nguyên logic hiện tại (handle → mũi tên co giãn, trong vùng + công cụ Chọn → SizeAll, ngoài vùng → Cross). |

Lý do chọn Hand cho nút bật và Arrow cho phần còn lại: Arrow cho người dùng biết "đã rời khỏi khu vực vẽ", Hand khẳng định "đây là chỗ bấm được". Nút tắt dùng Arrow để không gây hiểu lầm là bấm được.

**Đã chốt (Q1):** dùng con trỏ bàn tay cho nút bấm được. Avalonia có sẵn kiểu con trỏ `Hand` (trên Windows là con trỏ bàn tay chỉ tay của hệ thống) nên **không cần tự vẽ con trỏ** hay nạp file `.cur`.

### 4.2. Gộp logic tính con trỏ

Hiện tại logic con trỏ bị **lặp ở hai nơi** (khi di chuyển và khi thả chuột), và chính sự lặp này gây ra lỗi N2. Thiết kế mới:

- Tách thành **một hàm thuần duy nhất** "quyết định con trỏ" nhận vào: trạng thái vùng chọn, công cụ hiện tại, handle dưới chuột, chuột có trong vùng chọn không, kết quả hit-test toolbar (nút bật / nút tắt / nền toolbar / không phải toolbar). Hàm trả về **loại con trỏ** (một kiểu liệt kê nội bộ), chưa tạo đối tượng Cursor.
- Cả "di chuyển chuột" và "thả chuột" đều gọi chung hàm này.
- Chỉ gán lại Cursor cho control **khi loại con trỏ thay đổi** so với lần trước, và dùng lại các đối tượng Cursor đã tạo sẵn (hiện tại mỗi lần di chuột đều tạo mới một đối tượng Cursor — lãng phí và có thể gây nháy).

Hàm thuần này test được bằng unit test mà không cần mở cửa sổ.

---

## 5. Trạng thái hiển thị của nút (ToolButton)

### 5.1. Màu sắc tính từ tuỳ chỉnh của người dùng (không có màu cố định)

FShot không có "màu mặc định" cho giao diện Overlay: màu đi theo hai lựa chọn trong Cài đặt, đã có sẵn trong `ConfigSnapshot`:

| Cài đặt | Vai trò trong toolbar |
| :--- | :--- |
| `UiColor` (màu chính) | Màu nhấn: nền nút Active, tô nhẹ khi Hover/Pressed, viền. |
| `ContrastUiColor` (màu tương phản) | Nền tooltip (mục 6.5). |

Mọi màu trạng thái được **suy ra** từ hai màu này bằng một hàm thuần — gọi tạm là **"bảng màu toolbar"** — tính **một lần khi Overlay mở** (vì cấu hình được chụp lại lúc mở Overlay, không đổi trong khi chụp). Hàm vẽ chỉ đọc bảng màu đã tính sẵn, không tính lại mỗi frame.

#### Quy tắc suy màu

Ký hiệu: **U** = `UiColor`, **N** = nền toolbar.

| Trạng thái | Nền nút | Viền nút | Icon |
| :--- | :--- | :--- | :--- |
| Default | Không nền | Không viền | Như hiện tại |
| **Hover** | U, độ đậm 18% trộn trên N, bo góc 6px | 1px U, độ đậm 45% | Màu gốc, đậm hoàn toàn + phóng to (5.3) |
| **Pressed** | U, độ đậm 30% trên N | 1px U, độ đậm 60% | Màu gốc, phóng 1.08 |
| Active | U đặc | 2px: U làm **tối** đi 30% | **Chữ/icon tương phản** với U (xem dưới) |
| **Active + Hover** | U làm **sáng** lên 15% | 2px: U tối 30% | Như Active |
| Disabled | Không nền | Không viền | Như hiện tại (mờ 40%) |
| **Disabled + Hover** | Không đổi gì — nút tắt không sáng, không phóng | — | — |
| **Hover nút Hủy** | Hồng nhạt `#FFE4E6`, viền `#FDA4AF` — **cố định** | | |

Giải thích các ngoại lệ:
- **Nút Hủy** giữ màu hồng cố định vì màu ở đây mang **ý nghĩa** (cảnh báo huỷ), không phải màu trang trí — người dùng chọn U màu đỏ hay xanh thì "hủy" vẫn phải trông như hủy.
- **Icon trên nền Active:** hiện đang cố định màu trắng. Nếu người dùng chọn U sáng (vàng, trắng, xanh nhạt) thì icon trắng sẽ gần như biến mất. Quy tắc mới: tính độ sáng tương đối của U — U tối thì icon trắng, U sáng thì icon nâu đậm (màu icon mặc định). Đây cũng là tinh thần của `FR-TB-06` (tự chọn icon sáng/tối theo nền).

#### Bảo đảm hover luôn nhìn thấy được

Vì U do người dùng chọn tự do, có trường hợp U gần trùng màu nền toolbar (ví dụ chọn U màu kem/trắng) → tô 18% sẽ không thấy gì. Quy tắc phòng vệ:
1. Sau khi trộn, so độ tương phản giữa nền Hover và N.
2. Nếu quá thấp → thay U bằng phiên bản **tối hơn** của chính nó cho đến khi đủ phân biệt (hoặc dùng màu icon mặc định làm tint nếu U gần trắng/xám).
3. Ngoài màu, hover còn có **phóng icon** (5.3) và **con trỏ bàn tay** (mục 4), nên dù màu nhạt thế nào người dùng vẫn nhận ra.

#### Nền toolbar

Nền toolbar (kem `#FFFDF9`, viền `#E2E8F0`) hiện chưa có tuỳ chỉnh trong Cài đặt. Lần này **giữ nguyên**, nhưng cũng đưa vào "bảng màu toolbar" để sau này thêm tuỳ chỉnh (hoặc chế độ sáng/tối) chỉ cần sửa một chỗ.

#### Ví dụ với vài lựa chọn của người dùng (để kiểm tra bằng mắt)

| U người dùng chọn | Hover | Active | Icon trên Active |
| :--- | :--- | :--- | :--- |
| `#38BDF8` (xanh trời) | Xanh rất nhạt | Xanh trời, viền xanh đậm | Trắng → hoặc nâu nếu độ sáng vượt ngưỡng (kiểm tra khi test) |
| `#7C3AED` (tím) | Tím nhạt | Tím, viền tím đậm | Trắng |
| `#FACC15` (vàng) | Vàng nhạt | Vàng, viền vàng nâu | Nâu đậm |
| `#FFFFFF` (trắng) | Tint tự chuyển sang xám (quy tắc phòng vệ) | Trắng, viền xám | Nâu đậm |

### 5.2. Thay đổi ở hàm vẽ toolbar

- Hàm vẽ toolbar nhận thêm hai tham số: **chỉ số nút đang hover** và **chỉ số nút đang nhấn** (đều có thể là "không có").
- Thứ tự vẽ mỗi nút: nền trạng thái (Hover / Pressed / Active / Active+Hover) → viền → icon. Giữ nguyên toàn bộ phần vẽ icon hiện tại.
- Hàm vẽ tooltip là **một bước vẽ riêng, gọi sau cùng** trong lần vẽ canvas (sau toolbar, sau badge kích thước) để tooltip luôn nằm trên mọi thứ.
- Hàm vẽ toolbar nhận thêm **bảng màu toolbar** (5.1). Brush/pen được tạo từ bảng màu **một lần khi Overlay mở**, thay vì tạo mới mỗi frame như hiện nay — hover và hiệu ứng phóng làm tăng tần suất vẽ lại toolbar nên điểm này đáng làm luôn.
- Hàm vẽ nhận thêm **hệ số phóng của từng nút** (mục 5.3) thay vì kích thước icon cố định 24px.

### 5.3. Hiệu ứng phóng icon khi hover (đã chốt — Q4)

#### Thông số

| Trạng thái | Kích thước icon | Hệ số so với hiện tại |
| :--- | :--- | :--- |
| Default / Active / Disabled | 24px (như hiện tại) | 1.00 |
| Hover (nút bật) | **28px** | ≈ 1.17 |
| Pressed (đang nhấn) | 26px — "lún" xuống một chút | ≈ 1.08 |
| Hover trên nút tắt | 24px — **không phóng** | 1.00 |

- Chỉ **icon** phóng, **nền và viền nút giữ nguyên 36×36**. Nhờ vậy bố cục toolbar, vùng click và hit-test không thay đổi.
- Icon phóng quanh **tâm nút**. 28px trong ô 36px còn 4px mỗi bên nên không đè lên nút kế bên.
- Các chi tiết vẽ riêng của từng icon (highlight trắng, nét viền nâu, chấm sáng…) đều vẽ trong cùng một phép biến đổi tỉ lệ với icon, nên phóng to cùng nhau, không bị lệch.

#### Chuyển động

| Chuyển tiếp | Thời lượng | Đường cong |
| :--- | :--- | :--- |
| Vào hover (1.00 → 1.17) | 120 ms | Ease-out (nhanh lúc đầu, chậm lúc cuối) — cảm giác "nảy lên" |
| Rời hover (1.17 → 1.00) | 90 ms | Ease-in-out |
| Nhấn xuống (→ 1.08) | 60 ms | Tuyến tính |
| Thả chuột (→ 1.17 nếu còn đứng trên nút) | 90 ms | Ease-out |

- Mỗi nút có hệ số phóng **riêng**: rê nhanh từ nút A sang nút B thì A đang thu nhỏ lại trong khi B đang phóng to — trông mượt, không giật.
- Khi đang có ít nhất một nút đang chuyển động, canvas chạy một **bộ hẹn giờ khung hình (~60 fps)** để yêu cầu vẽ lại; khi mọi nút đã đứng yên ở giá trị đích thì **dừng hẳn** bộ hẹn giờ. Không có chuyển động thì không tốn CPU.
- Hệ số phóng tính theo **thời gian thực đã trôi qua**, không theo số khung hình, để máy chậm vẫn kết thúc đúng 120 ms.
- Trong lúc kéo (quét vùng chọn, vẽ…) mọi nút trở về 1.00 theo quy tắc 3.3-3.

#### Dữ liệu cần giữ thêm (bổ sung cho 3.1)

| Tên (khái niệm) | Ý nghĩa |
| :--- | :--- |
| Hệ số phóng hiện tại của từng nút | Mảng 18 phần tử, mặc định 1.00. |
| Hệ số đích + thời điểm bắt đầu + giá trị bắt đầu | Để tính chuyển động theo thời gian. |
| Bộ hẹn giờ khung hình | Chỉ chạy khi có nút đang chuyển động. |

#### Tuỳ chọn tắt hiệu ứng

Nếu Windows đang bật "Hiệu ứng hoạt hình" = tắt (Settings → Accessibility → Visual effects), icon nhảy thẳng tới kích thước đích, không có chuyển động. Đây là phần nice-to-have, làm nếu đọc được cài đặt này dễ dàng.

---

## 6. Tooltip gợi ý phím tắt (TooltipHint)

### 6.1. Nội dung

Một dòng gồm **tên tiếng Việt** của công cụ, theo sau là **ô phím tắt** (keycap). Sau khi bổ sung phím ở mục 6.6, mọi nút đều có phím tắt; trường hợp "chỉ hiện tên" vẫn được giữ để an toàn nếu sau này thêm nút mới chưa gán phím.

```
 ┌──────────────────────────┐
 │  Bút chì   ┌───┐          │
 │            │ P │          │
 │            └───┘          │
 └──────────────────────────┘
        ▲ (mũi nhọn chỉ vào nút — tuỳ chọn)

 Ví dụ khác:
   [ Hoàn tác   Ctrl+Z ]
   [ Làm lại    Ctrl+Shift+Z ]
   [ Đánh số    N ]           ← phím mới (mục 6.6)
   [ Hoàn tác  Ctrl+Z  · chưa có gì để hoàn tác ]   ← nút đang tắt
```

### 6.2. Bảng nội dung (nguồn sự thật cho tooltip)

Lấy theo hàm xử lý phím hiện tại trong `CaptureCanvas` và trạng thái trong `OverlayState`:

| Nút | Tên hiển thị | Phím tắt hiển thị | Ghi chú |
| :--- | :--- | :--- | :--- |
| SelectionTool | Chọn vùng | `S` | |
| PencilTool | Bút chì | `P` | |
| LineTool | Đường thẳng | `L` | |
| ArrowTool | Mũi tên | `A` | |
| RectangleTool | Hình chữ nhật | `R` | |
| CircleTool | Hình tròn | `C` | |
| MarkerTool | Bút dạ quang | `M` | |
| TextTool | Văn bản | `T` | |
| PixelateTool | Làm mờ | `B` | |
| InvertTool | Đảo màu | `I` | |
| CircleCounterTool | Đánh số | `N` | **Phím mới** (mục 6.6) |
| IconTool | Biểu tượng | `G` | **Phím mới** (mục 6.6) |
| UndoAction | Hoàn tác | `Ctrl+Z` | |
| RedoAction | Làm lại | `Ctrl+Shift+Z` | Còn có `Ctrl+Y`; chỉ hiện phím chính cho gọn |
| CopyAction | Sao chép | `Ctrl+C` | Còn có `Enter`; chỉ hiện phím chính |
| SaveAction | Lưu | `Ctrl+S` | |
| PinAction | Ghim lên màn hình | `Ctrl+P` | **Phím mới** (mục 6.6) |
| CancelAction | Hủy vùng chọn | `Esc` | `Esc` và nút Hủy cùng đi vào nhánh xoá vùng chọn trong `OverlayState` |

**Nơi đặt bảng:** tách làm hai phần (chi tiết ở mục 6.7):
- **Bảng phím tắt** trong module `ToolbarInteraction` (file `SkiaCanvas/ToolbarInteraction.fs`, biên dịch trước `CaptureCanvas`): nút → phím tắt hiển thị. Không phụ thuộc ngôn ngữ. Test đối chiếu với danh sách `Toolbar.tools` / `Toolbar.actions`.
- **Bảng chữ giao diện** (tên công cụ, ghi chú "chưa có gì để hoàn tác"…): nút → tên theo từng ngôn ngữ. Hàm xử lý phím **chưa** chuyển sang đọc từ bảng này ở lần sửa này (giảm rủi ro), nhưng có **unit test** bảo đảm:
- Mọi phần tử trong `tools` và `actions` đều có mục trong cả hai bảng, và có tên **tiếng Việt** (thêm công cụ mới mà quên tooltip → test đỏ).
- Phím tắt hiển thị không trùng nhau giữa các nút.

Giai đoạn sau (không thuộc lần này): đảo chiều để hàm xử lý phím cũng dùng chung bảng, tiến tới phím tắt tuỳ chỉnh.

### 6.3. Thời điểm hiện / ẩn

| Sự kiện | Hành vi |
| :--- | :--- |
| Chuột dừng trên một nút (lần đầu) | Chờ **450 ms** rồi mới hiện — tránh tooltip nhấp nháy khi chuột chỉ lướt qua. |
| Chuột chuyển sang nút kế bên trong khi tooltip đang hiện | Hiện **ngay** cho nút mới (chế độ "warm"), không chờ lại. |
| Chuột rời toolbar | Ẩn ngay. Chế độ "warm" còn hiệu lực **600 ms**; quay lại trong khoảng này thì hiện ngay. |
| Nhấn chuột trên nút | Ẩn ngay, và **không hiện lại** cho tới khi chuột sang nút khác (đúng thói quen trên Windows). |
| Nhấn bất kỳ phím nào / lăn chuột | Ẩn ngay. |
| Bắt đầu kéo / vẽ | Ẩn ngay (theo quy tắc 3.3-3). |
| Vào chế độ nhập văn bản (TextBox hiện) | Ẩn ngay và không hiện trong lúc đang gõ, để không đè lên vùng gõ IME. |

Cơ chế hẹn giờ dùng `DispatcherTimer` một lần + bộ đếm thế hệ, giống hệt cách badge kích thước (`FR-TB-07`) đang làm — không thêm cơ chế mới.

### 6.4. Vị trí

Tooltip đặt **về phía xa vùng chọn**, để không che nội dung đang chụp:

| Vị trí toolbar | Tooltip đặt ở | Căn chỉnh |
| :--- | :--- | :--- |
| BottomHorizontal (dưới vùng chọn) | Dưới nút, cách mép toolbar 6px | Căn giữa theo nút |
| TopHorizontal (trên vùng chọn) | Trên nút, cách 6px | Căn giữa theo nút |
| RightVertical (phải vùng chọn) | Bên phải nút, cách 6px | Căn giữa theo chiều dọc của nút |
| LeftVertical (trái vùng chọn) | Bên trái nút, cách 6px | Căn giữa theo chiều dọc của nút |

Xử lý tràn màn hình:
1. Nếu phía ưu tiên không đủ chỗ trong canvas → **lật** sang phía đối diện (có thể đè lên vùng chọn — chấp nhận vì chỉ là tạm thời).
2. Sau đó **kẹp** (clamp) toạ độ để tooltip luôn cách mép canvas tối thiểu 4px.
3. Mỗi màn hình có overlay riêng, nên chỉ cần kẹp trong phạm vi canvas hiện tại.

Hàm tính vị trí là **hàm thuần** (đầu vào: khung toolbar, khung nút, kích thước tooltip, kích thước canvas, kiểu đặt toolbar) → test được.

### 6.5. Kiểu dáng

Tooltip cũng **không có màu cố định**: nền lấy từ `ContrastUiColor` (chính là màu người dùng chọn cho lớp phủ tương phản), chữ tự chọn trắng hoặc đen theo độ sáng của nền. Kích thước giữ phong cách badge kích thước đang có:

| Thuộc tính | Giá trị |
| :--- | :--- |
| Nền | `ContrastUiColor`, độ đậm 92% |
| Chữ tên công cụ | Trắng nếu nền tối, đen nếu nền sáng; Segoe UI 13px (Meiryo / Yu Gothic UI khi hiển thị tiếng Nhật) |
| Bo góc | 6px |
| Đệm trong | ngang 8px, dọc 4px |
| Khoảng cách tên ↔ keycap | 8px |
| Keycap — nền | Màu chữ, độ đậm 12% |
| Keycap — viền | 1px màu chữ, độ đậm 35%, bo góc 4px |
| Keycap — chữ | Màu chữ, độ đậm 90%; Consolas 11px Semibold |
| Keycap — đệm | ngang 5px, dọc 1px |
| Ghi chú nút tắt | Màu chữ, độ đậm 55%; 11px |
| Bóng đổ | Không |

Ký hiệu phím ghép như `Ctrl+Shift+Z` vẽ thành **một keycap duy nhất** (không tách từng phím) để tooltip gọn. Tên phím (`Ctrl`, `Shift`, `Esc`) **không dịch**, giống nhau ở mọi ngôn ngữ.

Chữ trong tooltip được đo bằng `FormattedText` — kích thước tooltip phụ thuộc chữ (tiếng Nhật và tiếng Anh có độ dài khác tiếng Việt), cho nên luôn đo trước rồi mới tính vị trí (mục 6.4).

### 6.6. Bổ sung phím tắt mới (đã chốt — Q2)

| Nút | Phím mới | Lý do chọn | Đã kiểm tra trùng |
| :--- | :--- | :--- | :--- |
| Đánh số (CircleCounterTool) | `N` | **N**umber — dễ nhớ | Không trùng phím công cụ nào; `OverlayState` không xử lý chữ `N` |
| Biểu tượng (IconTool) | `G` | **G**raphic / sticker; các chữ I, K… đã dùng hoặc khó nhớ hơn | Không trùng |
| Ghim (PinAction) | `Ctrl+P` | **P**in, có Ctrl để không đụng phím `P` của Bút chì | `Ctrl+P` chưa được dùng (Ctrl đang dùng cho C, S, A, O, Z, Y) |

#### Điểm cần chú ý khi sửa hàm xử lý phím

1. **Thứ tự kiểm tra:** hàm xử lý phím hiện tại so khớp `P` **không xét phím Ctrl**, nên `Ctrl+P` hiện sẽ bị bắt nhầm thành "chọn Bút chì". Nhánh `Ctrl+P` phải đặt **trước** nhánh `P` (giống cách `Ctrl+C` đang đặt trước `C`).
2. **Ghim chỉ có tác dụng khi đã có vùng chọn:** trạng thái máy chỉ xử lý lệnh Ghim ở trạng thái `Selected`. Phím `Ctrl+P` sẽ gửi **đúng lệnh mà nút Ghim đang gửi** (`ToolbarAction PinAction`), nên tự động tuân theo quy tắc này — bấm khi chưa có vùng chọn thì không có gì xảy ra.
3. **Không bị bộ gõ tiếng Việt bắt mất:** giống các phím tắt hiện có, dùng phím vật lý (`e.Key`) chứ không dùng chuỗi ký tự, nên vẫn chạy khi đang bật Bamboo/Unikey. `G` và `N` không phải phím dấu của Telex/VNI.
4. **Đang nhập văn bản (TextBox hiện):** giữ nguyên quy tắc hiện tại — mọi phím đi vào TextBox, không chuyển công cụ.
5. **Cập nhật tài liệu:** thêm 3 phím vào bảng mục 8 của `12_04_ToolbarLayout.md` và ghi chú trong `11_05_InputHandling.md`.

### 6.7. Đa ngôn ngữ cho tooltip (đã chốt — Q3)

Lần này **chỉ hiển thị tiếng Việt**, nhưng cấu trúc chuẩn bị sẵn cho **tiếng Anh (en)** và **tiếng Nhật (ja)**.

#### Bảng chữ giao diện

- Module `UiText` (file `src/FShot.UI/Localization/UiText.fs`), chứa bảng: **khoá chuỗi** → **(vi, en, ja)**.
- Khoá chuỗi đặt theo dạng ổn định, không phụ thuộc tên hiển thị, ví dụ `toolbar.tool.pencil`, `toolbar.action.undo`, `toolbar.hint.nothingToUndo`.
- Lần này điền đủ cột **vi**; cột **en** và **ja** để trống.
- Khi tra chuỗi: lấy theo ngôn ngữ hiện tại → nếu trống thì **lùi về tiếng Việt** → nếu vẫn trống thì hiện chính khoá chuỗi (để dễ phát hiện chỗ thiếu khi test).
- Lý do dùng module F# thay vì file `.resx`: hiện dự án chưa có hạ tầng resource nào; module F# có kiểm tra lúc biên dịch, viết test duyệt toàn bộ bảng rất dễ. Nếu sau này cả cửa sổ Cài đặt cũng cần dịch thì cân nhắc chuyển sang `.resx` (một quyết định riêng, ngoài phạm vi tài liệu này).

| Khoá | vi | en | ja |
| :--- | :--- | :--- | :--- |
| `toolbar.tool.selection` | Chọn vùng | *(để sau)* | *(để sau)* |
| `toolbar.tool.pencil` | Bút chì | | |
| `toolbar.tool.line` | Đường thẳng | | |
| `toolbar.tool.arrow` | Mũi tên | | |
| `toolbar.tool.rectangle` | Hình chữ nhật | | |
| `toolbar.tool.circle` | Hình tròn | | |
| `toolbar.tool.marker` | Bút dạ quang | | |
| `toolbar.tool.text` | Văn bản | | |
| `toolbar.tool.pixelate` | Làm mờ | | |
| `toolbar.tool.invert` | Đảo màu | | |
| `toolbar.tool.circleCounter` | Đánh số | | |
| `toolbar.tool.icon` | Biểu tượng | | |
| `toolbar.action.undo` | Hoàn tác | | |
| `toolbar.action.redo` | Làm lại | | |
| `toolbar.action.copy` | Sao chép | | |
| `toolbar.action.save` | Lưu | | |
| `toolbar.action.pin` | Ghim lên màn hình | | |
| `toolbar.action.cancel` | Hủy vùng chọn | | |
| `toolbar.hint.nothingToUndo` | chưa có gì để hoàn tác | | |
| `toolbar.hint.nothingToRedo` | chưa có gì để làm lại | | |

#### Chọn ngôn ngữ

- Cấu hình đã có trường `UiLanguage` (giá trị `auto` / `vi` / `en`), nhưng **chưa có trong `ConfigSnapshot`** nên Overlay không đọc được. Bổ sung trường này vào `ConfigSnapshot` — đây là thay đổi duy nhất ở `FShot.Core`.
- `auto` → theo ngôn ngữ của Windows: Nhật → `ja`, Anh → `en`, Việt → `vi`, còn lại → `en` khi đã có bản dịch, **tạm thời → `vi`**.
- Bộ chuẩn hoá ngôn ngữ khi chuyển cấu hình từ Flameshot hiện chỉ nhận `vi`/`en`; cần thêm `ja` (`ja_jp`, `ja`).
- Font: tiếng Nhật trong Segoe UI sẽ rơi về font dự phòng của hệ thống và có thể trông lệch; khi ngôn ngữ là `ja` thì ưu tiên `Yu Gothic UI` / `Meiryo UI`.

---

## 7. Luồng sự kiện tổng hợp

### 7.1. Di chuyển chuột

```
PointerMoved
  ├─ (giữ nguyên) gửi PointerMoved vào OverlayState
  ├─ Đang kéo? ── có ──▶ xoá hover nếu còn, ẩn tooltip, con trỏ theo logic cũ ── kết thúc
  │      └─ không
  ├─ Toolbar có hiện? ── không ──▶ xoá hover, con trỏ theo logic cũ ── kết thúc
  │      └─ có
  ├─ Hit-test toolbar (cùng hàm với click) → NútBật i / NútTắt i / NềnToolbar / Ngoài
  ├─ Tính nút hover mới (NútBật i và NútTắt i đều tính là hover để có tooltip;
  │                       nhưng NútTắt không được tô sáng — xem 5.1)
  ├─ Khác nút hover cũ? ── có ──▶ cập nhật, xử lý tooltip theo 6.3, vẽ lại
  └─ Hàm quyết định con trỏ (mục 4) → gán Cursor nếu đổi loại
```

### 7.2. Nhấn chuột trên toolbar

- Giữ nguyên luồng click hiện tại (chọn công cụ / gọi action).
- Bổ sung: ẩn tooltip, đánh dấu "không hiện lại cho tới khi đổi nút", ghi nhận nút đang nhấn (nếu làm Pressed).

### 7.3. Thả chuột

- Xoá trạng thái Pressed.
- Con trỏ tính qua **cùng hàm quyết định con trỏ** → nếu đang đứng trên nút thì vẫn là Hand (sửa lỗi N2).

### 7.4. Chuột rời canvas

- Xoá hover, xoá Pressed, ẩn tooltip, vẽ lại một lần.

---

## 8. Hiệu năng

- Chỉ vẽ lại khi: nút hover đổi, tooltip hiện/ẩn, trạng thái Pressed đổi. Không vẽ lại khi chuột nhích trong cùng một nút.
- Hit-test toolbar hiện duyệt 18 nút bằng danh sách — đủ nhanh, nhưng có thể tính trực tiếp chỉ số nút từ toạ độ (chia cho bước 40px, có xét khoảng separator) nếu cần. Không bắt buộc cho lần này.
- Brush/Pen/Cursor tạo sẵn một lần, không tạo mới mỗi frame / mỗi lần di chuột.
- Log `[Toolbar] Drawing icon ...` đang ghi **mỗi nút mỗi frame**; khi hover làm tăng số lần vẽ lại, log này sẽ phình rất nhanh → nên bỏ hoặc chỉ ghi ở chế độ debug chi tiết.

---

## 9. Kiểm thử

### 9.1. Unit test (thêm vào `tests/FShot.UI.Tests`)

| Mã | Nội dung |
| :--- | :--- |
| UT-TBH-01 | Bảng tooltip có đủ mục cho mọi phần tử của `tools` và `actions`. |
| UT-TBH-02 | Không có hai nút trùng phím tắt hiển thị. |
| UT-TBH-03 | Hàm quyết định con trỏ: trên nút bật → Hand; nút tắt → Arrow; nền toolbar → Arrow; đang Moving dù ở trên toolbar → SizeAll; ngoài toolbar giữ đúng kết quả cũ (handle, trong vùng, ngoài vùng). |
| UT-TBH-04 | Hàm vị trí tooltip: 4 kiểu đặt toolbar ra đúng phía; tràn phía ưu tiên thì lật; luôn nằm trong canvas sau khi kẹp. |
| UT-TBH-05 | Hit-test tại khe hở giữa hai nút và tại separator trả về "nền toolbar", không trả về nút nào. |
| UT-TBH-06 | Hàm tính hệ số phóng theo thời gian: t = 0 trả về giá trị bắt đầu, t ≥ thời lượng trả về đúng giá trị đích, ở giữa luôn nằm giữa hai giá trị (không vượt quá). |
| UT-TBH-07 | Sau khi bổ sung phím mới, bảng tooltip không còn nút nào thiếu phím tắt. |
| UT-TBH-08 | Bảng màu toolbar: với U tối → icon Active trắng; U sáng (vàng, trắng) → icon Active nâu đậm. |
| UT-TBH-09 | Bảng màu toolbar: với U = trắng / kem / xám nhạt, nền Hover vẫn đủ tương phản với nền toolbar (quy tắc phòng vệ). |
| UT-TBH-10 | Tra chuỗi: ngôn ngữ `en`/`ja` chưa có bản dịch → lùi về tiếng Việt; khoá không tồn tại → trả về chính khoá. |
| UT-TBH-11 | Chọn ngôn ngữ từ `auto`: văn hoá `ja-JP` → `ja`, `vi-VN` → `vi`, `en-US` → `en`. |

### 9.2. Kiểm thử tay

1. Chọn vùng → rê chuột lên toolbar: con trỏ đổi sang bàn tay trên nút, mũi tên ở khe hở / separator.
2. Rê qua từng nút: nút sáng lên; đứng yên ~0,5 giây thì hiện tooltip đúng tên + phím.
3. Lướt nhanh dọc toolbar khi tooltip đang hiện: tooltip chuyển theo ngay, không chờ.
4. Rê lên Undo khi chưa vẽ gì: nút **không** sáng, con trỏ mũi tên, tooltip ghi "chưa có gì để hoàn tác".
5. Rê lên công cụ đang Active: vẫn thấy rõ là Active (nền xanh), chỉ sáng hơn một chút.
6. Click một công cụ: tooltip biến mất, không hiện lại cho tới khi sang nút khác; thả chuột con trỏ vẫn là bàn tay.
7. Kéo co giãn vùng chọn sao cho chuột đi ngang qua toolbar: **không** có nút nào sáng, không tooltip.
8. Thử đủ 4 vị trí toolbar (vùng chọn sát đáy, sát đỉnh, vùng chọn hẹp → toolbar dọc trái/phải): tooltip luôn ở phía xa vùng chọn và không tràn khỏi màn hình.
9. Hai màn hình, toolbar sát mép giữa hai màn: tooltip nằm gọn trong màn hình chứa toolbar.
10. Đang gõ chữ bằng TextTool (Bamboo / Unikey): rê qua toolbar không làm hiện tooltip đè lên vùng gõ.
11. Màn hình scale 125% / 150%: tooltip và nút hover không bị lệch so với icon.
12. Rê qua nút: icon phóng to mượt (~0,1 giây), nền nút không đổi kích thước; rời nút thì thu lại. Rê nhanh dọc toolbar không bị giật hay để lại icon phóng to "kẹt".
13. Giữ chuột trên nút: icon lún nhỏ lại một chút; thả ra thì nảy lại.
14. Rê qua Undo/Redo đang tắt: icon **không** phóng.
15. Phím mới: `N` → Đánh số, `G` → Biểu tượng, `Ctrl+P` → ghim vùng chọn. `Ctrl+P` **không** chuyển sang Bút chì. Thử cả khi đang bật bộ gõ tiếng Việt.
16. Vào Cài đặt đổi **màu chính** sang tím, vàng, trắng rồi chụp lại: nút Active, Hover, Pressed đổi theo màu; icon trên nền Active vẫn đọc được; Hover vẫn nhìn thấy khi màu là trắng. Nút Hủy vẫn hồng.
17. Đổi **màu tương phản** sang sáng (ví dụ trắng): tooltip đổi nền trắng, chữ đen.
18. Đặt ngôn ngữ `en`: tooltip vẫn hiện tiếng Việt (chưa có bản dịch), không lỗi, không hiện khoá chuỗi.
19. Đứng yên không rê chuột: dùng Task Manager thấy CPU của FShot về gần 0 (bộ hẹn giờ khung hình đã dừng).

---

## 10. Quyết định đã chốt (2026-12-03)

| # | Câu hỏi | Quyết định | Áp dụng ở |
| :--- | :--- | :--- | :--- |
| Q1 | Con trỏ trên nút: Hand hay Arrow? | **Hand** (bàn tay) cho nút bấm được; Arrow cho nút tắt và nền toolbar. Dùng con trỏ có sẵn của hệ thống. | Mục 4 |
| Q2 | Thêm phím tắt cho Đánh số, Biểu tượng, Ghim? | **Có:** `N`, `G`, `Ctrl+P`. | Mục 6.2, 6.6 |
| Q3 | Ngôn ngữ tooltip | **Tiếng Việt** lần này; gom chữ vào bảng có sẵn cột **en**, **ja** để bổ sung sau. | Mục 6.7 |
| Q4 | Hiệu ứng Pressed và phóng icon khi hover | **Có cả hai:** icon 24 → 28px khi hover, 26px khi nhấn, có chuyển động. | Mục 5.1, 5.3 |
| Q5 | Màu theme | **Không có màu mặc định** — màu toolbar và tooltip tính từ `UiColor` / `ContrastUiColor` mà người dùng chỉnh. `12_02` / `12_04` sẽ sửa để mô tả **quy tắc suy màu** thay vì mã màu cố định. | Mục 5.1, 6.5 |

---

## 11. Kế hoạch triển khai (thứ tự đề xuất)

Mỗi bước build + chạy test được độc lập, có thể dừng lại kiểm tra sau từng bước.

1. Bảng phím tắt trong module `Toolbar` + module `UiText` (cột vi) + thêm `UiLanguage` vào `ConfigSnapshot` + UT-TBH-01/02/07/10/11.
2. Hàm quyết định con trỏ thuần + gộp hai chỗ tính con trỏ + con trỏ Hand + UT-TBH-03. (Sau bước này lỗi "vẫn là dấu +" đã hết.)
3. Thêm phím `N`, `G`, `Ctrl+P` vào hàm xử lý phím (chú ý thứ tự `Ctrl+P` trước `P`).
4. Hàm thuần "bảng màu toolbar" từ `UiColor` / `ContrastUiColor` + UT-TBH-08/09; chuyển màu Active đang hard-code sang bảng màu này.
5. Trạng thái hover trong `CaptureCanvas` + truyền vào hàm vẽ toolbar + vẽ trạng thái Hover / Pressed / Active+Hover / Danger. Xử lý PointerExited.
6. Hiệu ứng phóng icon: hệ số phóng từng nút + bộ hẹn giờ khung hình tự dừng + UT-TBH-06.
7. Hàm vị trí tooltip thuần + UT-TBH-04, rồi phần vẽ tooltip + hẹn giờ hiện/ẩn.
8. Dọn hiệu năng (brush/cursor tạo sẵn, giảm log vẽ icon) + cập nhật `12_01`, `12_02`, `12_04` (quy tắc suy màu), `11_05` (phím mới), bổ sung `FR-TB-08/09` vào SRS.
9. Kiểm thử tay theo 9.2, ghi report vào `docs/099.Report/`.
