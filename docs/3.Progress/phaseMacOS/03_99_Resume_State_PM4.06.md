# Resume State — `PM4.06` (Zero-Regression Done + Ma trận QA macOS)

---

## Thông tin Session

- **Task:** `PM4.06` — Ma trận QA trên macOS thực tế & chốt Zero-Regression Windows/Linux.
- **Trạng thái:** `IN PROGRESS` (**28 / 29 hoàn thành (97%)** — toàn bộ code, đóng gói `.app`/`.dmg`, ký ad-hoc, CI tách riêng, và kiểm tra Zero-Regression đã **DONE**; chỉ còn các mục QA thủ công trên phần cứng macOS thực tế và kiểm chứng CI sau khi push).

---

## Kết quả Kiểm tra Zero-Regression (`ac64a70..HEAD` + working tree)

Lệnh đã chạy:
```bash
git diff --stat ac64a70..HEAD -- src/FShot.Platform.Win32/ src/FShot.Platform.Linux/ src/FShot.Core/ src/FShot.Rendering.Skia/ src/FShot.Platform.Abstractions/ src/FShot.Platform.Common/ FShot.Packaging/ packaging/linux/ .github/workflows/ci.yml .github/workflows/release.yml src/FShot.UI/
```
- `src/FShot.Platform.Win32/` → **rỗng (0 thay đổi)**.
- `src/FShot.Platform.Linux/` → **rỗng (0 thay đổi)**.
- `src/FShot.Core/` → **rỗng (0 thay đổi)**.
- `src/FShot.Rendering.Skia/` → **rỗng (0 thay đổi)**.
- `src/FShot.Platform.Abstractions/` → **rỗng (0 thay đổi)**.
- `src/FShot.Platform.Common/` → **rỗng (0 thay đổi)**.
- `FShot.Packaging/` → **rỗng (0 thay đổi)**.
- `packaging/linux/` → **rỗng (0 thay đổi)**.
- `.github/workflows/ci.yml` & `.github/workflows/release.yml` → **rỗng (0 thay đổi)**.
- `src/FShot.UI/` → **rỗng (0 thay đổi trong toàn bộ Sub-Phase 4)**.

---

## Kết quả Build & Test Đã Có

- `dotnet test tests/FShot.Platform.MacOS.Tests/FShot.Platform.MacOS.Tests.fsproj --no-restore` → **PASS (`94 / 94` tests, `0` failed)**.
- `packaging/macos/out/FShot.app` (**114 MB**) và `packaging/macos/out/FShot-1.0.2-arm64.dmg` (**47 MB**) → build sạch (bỏ `.pdb`/`.xml`), ký ad-hoc Hardened Runtime (`codesign --verify --deep --strict`: `valid on disk`), `--version` → `FShot 1.0.2`.
- User đã verify trực tiếp trên máy Mac local: khởi động, mở Settings, popup TCC **Screen Recording**, và chụp màn hình hoạt động tốt.

---

## Ma trận QA Thực tế 10 Mục trên macOS

| # | Nhóm kiểm thử | Trạng thái | Ghi chú |
| :--- | :--- | :---: | :--- |
| 1 | TCC Permissions (Screen Recording) | **PASS** | Đã sửa `MacCaptureService.fs` gọi `ensureScreenRecordingPermissionOnce()`; user xác nhận prompt & chụp chạy tốt |
| 2 | Màn hình & Tọa độ (Retina `2x` / Mixed-DPI / `X < 0`) | Chờ QA | Cần test với màn ngoài đặt bên trái |
| 3 | Color Space (`Display P3` → `sRGB`) | Chờ QA | So sánh màu dán sang Preview/Chrome |
| 4 | Spaces & Fullscreen (Safari/VS Code fullscreen) | Chờ QA | Kiểm tra overlay mở đúng Space hiện tại |
| 5 | Notch (`safeAreaInsets.top`) | Chờ QA | Kéo sát mép trên trên MacBook có tai thỏ |
| 6 | Auto-hide Menu Bar / Dock | Chờ QA | Rê sát mép khi đang chọn vùng |
| 7 | Clipboard One-Shot (`fshot full -c` từ Terminal) | Chờ QA | Dán `Cmd+V` sau khi CLI thoát |
| 8 | Unix Socket Path (`$TMPDIR` > 90 ký tự) | Chờ QA | Đã có unit test; kiểm tra thực tế nếu cần |
| 9 | Global Hotkeys (Carbon, `Cmd+Shift+X`, xung đột `Cmd+Shift+4`) | Chờ QA | Lưu ý: hotkey mặc định `PrintScreen` không có trên bàn phím Mac chuẩn |
| 10 | Font Việt & Nhật (`TextTool`, `vi`/`ja`) | Chờ QA | Kiểm tra dấu tiếng Việt & Kanji/Kana |

---

## Lưu ý Nhỏ Sau QA (Tùy chọn Polish)

- Log runtime có 2 cảnh báo nhẹ:
  1. `[Hotkey] Partially registered (1 failed): PrintScreen is not available on standard macOS keyboards` (nên cân nhắc đổi default hotkey riêng trên macOS ở bản cập nhật sau).
  2. `[Startup] IoError "SMAppService.unregister failed (code -2)"` khi chưa từng bật launch-at-login.
- Sau khi push `.github/workflows/macos-build.yml`, kiểm tra CI Windows (`ci.yml`), Linux (`release.yml`) và macOS (`macos-build.yml`) trên GitHub Actions.
