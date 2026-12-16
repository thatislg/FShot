---
title: Chính sách quyền riêng tư F-Shot
lang: vi
---

# F-Shot — Chính sách quyền riêng tư

[English](index.html) · **Tiếng Việt** · [日本語](ja.html)

_Có hiệu lực từ: 16/12/2026_

F-Shot là công cụ chụp và chú thích màn hình cho Windows. Chính sách này giải thích ứng dụng làm gì với dữ liệu của bạn.

## Tóm tắt

F-Shot **không thu thập, không gửi đi và không chia sẻ bất kỳ dữ liệu cá nhân nào**. Ứng dụng không có tài khoản, quảng cáo, phân tích hay telemetry, và không kết nối internet. Mọi dữ liệu đều nằm trên máy của bạn.

## Dữ liệu F-Shot xử lý trên máy bạn

| Dữ liệu | Mục đích | Lưu ở đâu |
|---------|----------|-----------|
| Nội dung màn hình | Để chụp ảnh khi bạn yêu cầu (chỉ khi bạn bắt đầu chụp) | Trong bộ nhớ cho tới khi bạn lưu, copy hoặc đóng |
| Ảnh bạn lưu | Lưu vào thư mục bạn chọn (mặc định: Pictures) | Trên ổ đĩa của bạn, do bạn quản lý |
| Clipboard | Khi bạn chọn Copy, ảnh (hoặc đường dẫn file đã lưu) được đưa vào clipboard Windows | Clipboard Windows |
| Ảnh tạm | "Mở bằng ứng dụng khác" ghi một file PNG tạm vào `%TEMP%\FShot` | Thư mục tạm của bạn |
| Cài đặt | Tùy chọn của bạn (phím tắt, màu, ngôn ngữ, thư mục lưu…) | `%APPDATA%\FShot\config.json` (vùng lưu riêng của ứng dụng khi cài từ Microsoft Store) |
| Cài đặt Flameshot | Nếu có file cấu hình Flameshot, F-Shot có thể đọc một lần để nhập tùy chọn của bạn | Chỉ đọc, không gửi đi đâu |
| Nhật ký chẩn đoán | Sự kiện kỹ thuật (có thể chứa đường dẫn file) để hỗ trợ xử lý lỗi; ghi đè mỗi lần khởi động | `%TEMP%\FShot\logs` |
| Bàn phím | Hook bàn phím hệ thống chỉ để nhận phím tắt chụp bạn đã đặt (ví dụ PrintScreen). Không lưu hay ghi lại phím bạn gõ | Không lưu |

## Khởi động cùng Windows

Nếu bạn bật "Khởi động cùng Windows", F-Shot sẽ tự chạy khi bạn đăng nhập. Bạn có thể tắt trong cài đặt F-Shot hoặc trong Windows Settings › Apps › Startup.

## Bên thứ ba

F-Shot không gửi dữ liệu cho chúng tôi hay bất kỳ bên thứ ba nào. Nếu bạn cài từ Microsoft Store, Microsoft có thể thu thập dữ liệu theo chính sách riêng của họ (ví dụ dữ liệu cài đặt, lỗi): <https://privacy.microsoft.com/privacystatement>.

## Trẻ em

F-Shot không thu thập dữ liệu của bất kỳ ai, kể cả trẻ em.

## Xóa dữ liệu

Gỡ cài đặt bản Microsoft Store sẽ xóa cài đặt của ứng dụng. Bạn cũng có thể xóa các thư mục nêu trên bất cứ lúc nào. Ảnh bạn đã lưu vẫn nằm ở nơi bạn lưu cho tới khi bạn tự xóa.

## Thay đổi

Nếu chính sách thay đổi, phiên bản mới sẽ được đăng tại trang này kèm ngày hiệu lực mới.

## Liên hệ

Câu hỏi hoặc góp ý: tạo issue tại <https://github.com/thatislg/FShot/issues>.
