# Ảnh chụp màn hình cho Microsoft Store

Mỗi ngôn ngữ một thư mục: `en-US`, `vi-VN`, `ja-JP` (đổi ngôn ngữ giao diện F-Shot trong Settings trước khi chụp).
Khi có tính năng mới thì ghi đè ảnh cũ; bản cũ vẫn còn trong lịch sử git.

## Yêu cầu của Store
- Định dạng **PNG** (khuyên dùng), tối đa 50 MB/ảnh.
- Kích thước khuyến nghị **1920×1080** (ngang); tối thiểu 1366×768.
- Mỗi ngôn ngữ **1–10 ảnh** (bắt buộc ít nhất 1). Ảnh đầu tiên là ảnh nổi bật nhất trên trang Store.
- Không chèn thông tin cá nhân, tên thật, email, tab trình duyệt riêng tư… vào ảnh.

## Danh sách ảnh gợi ý (đặt tên theo thứ tự hiển thị)
| File | Nội dung |
|------|----------|
| `01-select-region.png` | Overlay đang chọn vùng: vùng ngoài bị phủ tối, 8 điểm neo, thanh công cụ |
| `02-annotate.png` | Ảnh đã chú thích: mũi tên, khung chữ nhật, chữ, làm mờ (pixelate) |
| `03-copy-paste.png` | Ảnh vừa copy được dán vào app chat / trình duyệt (giữ nền trong suốt) |
| `04-pin.png` | Ảnh được ghim nổi trên các cửa sổ khác |
| `05-settings.png` | Cửa sổ Settings (phím tắt, thư mục lưu, ngôn ngữ, khởi động cùng Windows) |
| `06-tray.png` | Menu khay hệ thống (Capture, Quick launcher, Settings, About) |

Mẹo: dùng một hình nền desktop gọn gàng, độ phân giải màn hình 1920×1080, scale 100% để ảnh nét.
Nén bằng TinyPNG trước khi commit nếu muốn repo nhẹ hơn.
