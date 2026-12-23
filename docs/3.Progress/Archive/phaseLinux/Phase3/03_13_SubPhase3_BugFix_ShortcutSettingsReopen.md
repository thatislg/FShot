# BÁO CÁO — Bug: apply/save setting khiến GNOME mở lại dialog shortcut hệ thống

> Ngày: 2026-12-21.
> Loại: Bug runtime (Wayland), phát hiện sau khi fix bug "đứng hình khi đổi setting" (03_12).
> Trạng thái: **Đã xác định root cause + đã áp patch, build/test xác nhận OK** (chưa đóng gói lại .deb).

---

## 1. Triệu chứng

- Sau khi fix xong bug lag (03_12) và cài bản **1.0.1**, hiện tượng đứng hình đã hết.
- **Triệu chứng mới:** mỗi lần bấm **Apply** hoặc **Save & Close** trong cửa sổ Settings, GNOME lại **mở dialog/setting shortcut hệ thống** (GlobalShortcuts portal), dù phím tắt đã được cấu hình từ trước.

---

## 2. Root cause

**File:** `src/FShot.Platform.Linux/Wayland/WaylandPortalHotkeyService.fs`

Luồng mỗi lần Save (kể cả khi chỉ đổi màu / ngôn ngữ, phím tắt KHÔNG đổi):

`SettingsWindow.Save` → `ApplyConfigAfterSave` → `applyHotkeyConfig()` →
`IGlobalHotkeyService.UpdateBindings(bindings)` → `bindShortcuts` → portal `BindShortcuts`.

- `applyHotkeyConfig()` (App.axaml.fs) **luôn** gọi `UpdateBindings` với danh sách phím xây lại từ config, bất kể phím có thay đổi hay không.
- `UpdateBindings` **luôn** gọi `BindShortcuts` lại. Trên GNOME, mỗi lần gọi `BindShortcuts` trên GlobalShortcuts portal lại khiến compositor hiện dialog cấp quyền/cấu hình shortcut → đúng triệu chứng "mở shortcut setting hệ thống".

Cộng thêm, có thể có **2 lần** gọi `BindShortcuts` cho một lần Save: một lần từ `ApplyConfigAfterSave` (tức thì) và một lần từ `startConfigWatcher` (sau ~300ms khi `config.json` bị ghi) — cả hai đều trỏ cùng danh sách phím.

### Phạm vi ảnh hưởng
- **Chỉ Wayland** (dùng `WaylandPortalHotkeyService`). X11 (`X11GlobalHotkeyService.UpdateBindings` → `XGrabKey`) không hiện dialog, không bị.

---

## 3. Patch đã áp dụng

Thêm trạng thái `currentBindings` để bỏ qua re-bind khi danh sách phím không đổi:

1. Thêm field `let mutable currentBindings: HotkeyBinding list option = None`.
2. `startInternal` (nhánh `Ok`) gán `currentBindings <- Some bindings`.
3. `stopInternal` reset `currentBindings <- None`.
4. `UpdateBindings`: nếu `currentBindings = Some bindings` thì trả về `DelegatedToDesktopPortal` **ngay, không gọi `BindShortcuts`**; ngược lại mới `Task.Run` bind và cập nhật `currentBindings`.

> `HotkeyBinding`/`ParsedHotkey`/`LogicalHotkeyKey` đều là record/DU có structural equality → so sánh bằng `=` là chính xác.

---

## 4. Kết quả build/test

- Build: `~/.dotnet/dotnet build FShot.Linux.slnf --no-restore -c Release -m:1 -nodeReuse:false` → **0 error** (1 warning có sẵn ở `FShot.UI.Tests`).
- Test: `~/.dotnet/dotnet test tests/FShot.Platform.Linux.Tests/... --no-restore -c Release -m:1 -nodeReuse:false` → **61/61 passed**.

---

## 5. Việc cần làm tiếp

- [ ] Người dùng **build lại `.deb` / tải release mới** và kiểm chứng trên GNOME: đổi màu/ngôn ngữ rồi Save → **không** còn mở dialog shortcut; đổi phím tắt rồi Save → portal vẫn hiện dialog (kỳ vọng, vì phím thực sự đổi).
- [ ] Cân nhắc bump version **1.0.1 → 1.0.2** (nếu release lại).
- [ ] Commit riêng patch này.

---

## 6. Files liên quan

- `src/FShot.Platform.Linux/Wayland/WaylandPortalHotkeyService.fs` — **đã sửa** (root cause).
- `src/FShot.UI/App.axaml.fs` — `applyHotkeyConfig` (luồng gọi, không sửa).
- `src/FShot.UI/Windows/SettingsWindow.axaml.fs` — `Save`/`TryApplyRuntime` (luồng gọi, không sửa).
- `src/FShot.Platform.Linux/Dbus/PortalRequestExecutor.fs` — nơi thực thi `BindShortcuts` (không sửa).

---

## 7. Ghi chú tái sử dụng (đừng đoán lại)

- **GlobalShortcuts portal (`BindShortcuts`) là tác vụ "đắt" + có side effect UI** (GNOME hiện dialog): KHÔNG gọi lại khi phím không đổi. Phải track `currentBindings` và so sánh structural equality trước khi rebind.
- `applyHotkeyConfig()` được gọi từ 2 nguồn cho cùng một lần Save (`ApplyConfigAfterSave` + `startConfigWatcher`) → fix bằng change-detection trong service giúp lần gọi thứ 2 trở thành no-op.
