# GlobalHotkeysStrategy — Thiết kế Phím tắt Toàn cục trên macOS

> Tài liệu này thiết kế `MacGlobalHotkeyService` trong `FShot.Platform.MacOS`, hiện thực hóa `IGlobalHotkeyService` mà không yêu cầu quyền Accessibility ở chế độ mặc định và không xung đột với phím tắt gốc của macOS.

---

## 1. So sánh Hai Cơ chế Bắt Phím tắt Toàn cục trên macOS

| Tiêu chí | Carbon `RegisterEventHotKey` (Mặc định) | `CGEventTap` (Tùy chọn mở rộng tương lai) |
| :--- | :--- | :--- |
| **Quyền TCC Accessibility** | **Không yêu cầu** | **Bắt buộc** (`AXIsProcessTrusted`) |
| **Hoạt động khi `LSUIElement = true`** | Hoạt động ổn định qua `GetApplicationEventTarget()` | Hoạt động khi đã có quyền & run loop riêng |
| **Hỗ trợ `Cmd+Shift+X`, `Ctrl+Alt+S`, `F13`...** | Rất tốt | Rất tốt |
| **Hỗ trợ phím đơn không modifier (`PrintScreen`)** | Bàn phím Mac không có phím `PrtSc` | Có (nhưng ít cần trên Mac) |
| **Rủi ro bảo mật / App Review / Sandbox** | Thấp (được nhiều app lớn như Raycast/Rectangle/Shottr dùng) | Cao hơn (dễ bị coi là keylogger nếu không giải thích rõ) |
| **Ảnh hưởng hiệu năng gõ phím** | Không (kernel chỉ dispatch đúng tổ hợp đã đăng ký) | Mọi sự kiện phím toàn hệ thống đều đi qua callback |

**Quyết định thiết kế:**
- Sử dụng **Carbon `RegisterEventHotKey`** làm backend mặc định trong `MacGlobalHotkeyService`.
- Vì Carbon API chạy trong sự kiện hệ thống trên Main RunLoop, không cần tạo thread lắng nghe riêng và **không bao giờ** làm chậm thao tác gõ phím của người dùng.

---

## 2. Ánh xạ `KeyModifiers` & `LogicalHotkeyKey` (Kế thừa `Abstractions`)

Tầng `FShot.Platform.Common.Hotkeys.HotkeyParser` đã tách sẵn mô hình phím logic trung lập — `MacGlobalHotkeyService` chỉ cần bảng ánh xạ sang mã Carbon:

### 2.1 Ánh xạ Phím Bổ trợ (`KeyModifiers` → Carbon `UInt32`)
| `KeyModifiers` (`Abstractions`) | Phím trên macOS | Cờ Carbon |
| :--- | :--- | :--- |
| `KeyModifiers.Meta` | **Command (`⌘`)** | `cmdKey` (`0x0100`) |
| `KeyModifiers.Shift` | **Shift (`⇧`)** | `shiftKey` (`0x0200`) |
| `KeyModifiers.Alt` | **Option (`⌥`)** | `optionKey` (`0x0800`) |
| `KeyModifiers.Ctrl` | **Control (`⌃`)** | `controlKey` (`0x1000`) |

### 2.2 Ánh xạ Phím Logic (`LogicalHotkeyKey` → Carbon Virtual KeyCode `kVK_*`)
- `Letter 'A'..'Z'` → `kVK_ANSI_A` .. `kVK_ANSI_Z` (lưu ý: thứ tự mã `kVK_ANSI_*` **không liên tiếp theo bảng chữ cái**, bắt buộc dùng bảng tra tường minh).
- `Digit 0..9` → `kVK_ANSI_0` .. `kVK_ANSI_9`.
- `Function 1..20` → `kVK_F1` .. `kVK_F20`.
- Các phím điều hướng/chức năng (`Space`, `Enter`, `Escape`, `Tab`, `Backspace`, `Delete`, `Home`, `End`, `PageUp`, `PageDown`, `Arrow*`).
- `PrintScreen`: trên macOS không có mã phím tương ứng chuẩn trên bàn phím Apple → nếu cấu hình người dùng (hoặc file `config.json` chép từ Windows/Linux sang) vẫn chứa `PrintScreen`, trả về trạng thái `PartiallyRegistered` kèm lý do rõ ràng (hoặc bỏ qua êm ái khi `key == PrintScreen`) để không làm hỏng các phím tắt còn lại.

---

## 3. Phím tắt Mặc định & Tránh Xung đột với Hệ thống macOS

Các tổ hợp mặc định của macOS đã bị chiếm bởi `screencapture` gốc:
- `Cmd+Shift+3` (chụp toàn màn hình)
- `Cmd+Shift+4` (chụp vùng chọn / cửa sổ)
- `Cmd+Shift+5` (mở thanh Screenshot & Screen Recording)

**Thiết kế mặc định an toàn cho macOS (chỉ áp dụng khi sinh config mới trên `OsKind.MacOS`):**
- `CaptureGui`: **`Cmd+Shift+X`** (hoặc **`Ctrl+Shift+A`** — cần chốt khi triển khai; không xung đột hệ thống, dễ bấm 1 tay).
- `CaptureFullScreen`: **`Cmd+Shift+Alt+3`** (hoặc để trống mặc định).
- `CaptureScreenAtCursor`: để trống mặc định.
- **Lưu ý bảo toàn Windows/Linux:** không sửa giá trị mặc định trong `FShot.Core` / `ConfigStore` vốn đang dùng `PrintScreen` cho Windows/Linux; việc áp default riêng cho macOS chỉ xảy ra trong nhánh khởi tạo macOS của `MacPlatformServicesFactory` hoặc khi user mở Settings đổi phím trên macOS.

---

## 4. Dynamic Rebinding & Trạng thái Đăng ký

- Lưu bảng ánh xạ `hotkeyId (UInt32) -> (EventHotKeyRef, HotkeyAction)` nội bộ trong `MacGlobalHotkeyService`.
- Khi `UpdateBindings(bindings)` được gọi:
  1. So sánh với danh sách binding đang hoạt động hiện tại; nếu **không thay đổi**, bỏ qua không unregister/register lại (áp dụng bài học fix lag từ Linux `03_13_SubPhase3_BugFix_ShortcutSettingsReopen.md`!).
  2. Nếu thay đổi, gọi `UnregisterEventHotKey` cho toàn bộ ID cũ rồi đăng ký lại bộ ID mới bằng signature 4-char cố định `'FSHt'`.
- Khi một tổ hợp bị ứng dụng khác (hoặc chính macOS) chiếm trước, `RegisterEventHotKey` trả lỗi khác `noErr` (`0`) → ghi nhận vào danh sách `failedKeys` và trả `HotkeyRegistrationStatus.PartiallyRegistered`.
- Khi `Stop()` hoặc `Dispose()` được gọi, gỡ `EventHandlerRef` và toàn bộ `EventHotKeyRef` để không rò rỉ tài nguyên Carbon.
