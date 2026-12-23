# F-Shot trên macOS — Hướng dẫn cài đặt & cấp quyền

## 1. Cài đặt lần đầu
1. Mở file `FShot-<version>-arm64.dmg` và kéo **F-Shot** vào thư mục **Applications**.
2. Mở **F-Shot** từ **Applications**.
3. Khi macOS yêu cầu quyền **Screen Recording (Ghi màn hình)**:
   - Chọn **Open System Settings**.
   - Bật công tắc cho **F-Shot** trong *System Settings → Privacy & Security → Screen & System Audio Recording*.
   - Thoát và mở lại **F-Shot** một lần để quyền có hiệu lực.

## 2. Khắc phục khi cập nhật bản test chưa ký (ad-hoc)
Bản build phát hành chính thức (ký bằng *Apple Developer ID* + *Notarize*) sẽ tự giữ nguyên quyền qua các lần cập nhật.  
Với bản test chưa ký, mỗi lần build lại có thể đổi chữ ký số khiến macOS kẹt mục quyền cũ:

- **Cách 1 (giao diện):** Vào *System Settings → Privacy & Security → Screen & System Audio Recording*, chọn dòng **F-Shot** cũ, bấm dấu **`−`** để xóa, sau đó mở lại bản mới và cấp quyền lại.
- **Cách 2 (Terminal):** Chạy lệnh sau rồi mở lại **F-Shot** để cấp quyền từ đầu:
  ```bash
  tccutil reset ScreenCapture org.fshot.FShot
  ```

## 3. Đóng gói lại
```bash
bash packaging/macos/build-app.sh
bash packaging/macos/build-dmg.sh
```
Output nằm trong `packaging/macos/out/`.
