# Resume State — `PM4.05`

---

## Thông tin Session

- **Task vừa hoàn thành:** `PM4.05` — Thiết lập workflow GitHub Actions tách riêng `.github/workflows/macos-build.yml` (`macos-latest`).
- **Trạng thái:** `DONE` (**Sub-Phase 4: 5 / 6 — Tổng tiến độ: 28 / 29 (97%)**)
- **Task tiếp theo:** `PM4.06` — Ma trận QA thực tế trên macOS & chốt zero-regression Windows/Linux.
- **Tài liệu thiết kế cần đọc ở session mới:**
  - [04_02_ExecutionPlanAndTesting.md](file:///Users/lmo1720/Self-App/FShot/docs/2.Design/Phase3/04_MacOS_Packaging_And_CI/04_02_ExecutionPlanAndTesting.md) (mục 2–3)
  - [03_40_SubPhase4_Packaging_Signing_CI_Progress.md](file:///Users/lmo1720/Self-App/FShot/docs/3.Progress/phaseMacOS/03_40_SubPhase4_Packaging_Signing_CI_Progress.md)

---

## Tóm tắt Thay đổi

- **Files mới tạo:**
  - [macos-build.yml](file:///Users/lmo1720/Self-App/FShot/.github/workflows/macos-build.yml):
    - Tách hoàn toàn khỏi `ci.yml` và `release.yml`.
    - Trigger chỉ khi đụng `src/FShot.Platform.MacOS/**`, `tests/FShot.Platform.MacOS.Tests/**`, `packaging/macos/**`, `.github/workflows/macos-build.yml`, push tag `v*`, hoặc `workflow_dispatch` (chọn `osx-arm64`, `osx-x64`, hoặc `both`).
    - Job `test`: build `libfshot_macos.dylib` + `dotnet test FShot.MacOS.slnf -c Release`.
    - Job `package`: mặc định chỉ build `osx-arm64` trên PR/push để tiết kiệm phút CI macOS (`osx-x64` chạy trên tag `v*` hoặc khi chọn `workflow_dispatch`).
    - Ký Developer ID + notarization + staple chỉ chạy khi đã cấu hình Apple secrets (`APPLE_CERTIFICATE_BASE64`, `CODESIGN_IDENTITY`, và tùy chọn `APPLE_ID`/`APPLE_TEAM_ID`/`APPLE_APP_PASSWORD`); nếu thiếu thì fallback ký `--ad-hoc`.
    - Upload artifact `packaging/macos/out/*.dmg` (không bị `.gitignore`).
  - [03_99_Resume_State_PM4.05.md](file:///Users/lmo1720/Self-App/FShot/docs/3.Progress/phaseMacOS/03_99_Resume_State_PM4.05.md).
- **Fix local đã verify cùng session:**
  - [MacCaptureService.fs](file:///Users/lmo1720/Self-App/FShot/src/FShot.Platform.MacOS/Capture/MacCaptureService.fs): đổi default permission check sang `MacTccPermissionHelper.ensureScreenRecordingPermissionOnce()` để macOS hiện hộp thoại xin quyền Screen Recording tối đa 1 lần (đã rebuild, `94/94` tests pass, và user xác nhận chụp màn hình chạy ổn).
- **Files hiện hữu đã sửa (đúng scope):**
  - [03_00_MacOS_Progress_Overview.md](file:///Users/lmo1720/Self-App/FShot/docs/3.Progress/phaseMacOS/03_00_MacOS_Progress_Overview.md)
  - [03_40_SubPhase4_Packaging_Signing_CI_Progress.md](file:///Users/lmo1720/Self-App/FShot/docs/3.Progress/phaseMacOS/03_40_SubPhase4_Packaging_Signing_CI_Progress.md)
- **Kiểm tra Zero-Regression Windows/Linux:**
  - `git diff --stat .github/workflows/ci.yml .github/workflows/release.yml` → **rỗng**.

---

## Quyết định / Lưu ý Cho `PM4.06`

- Cần hoàn thiện ma trận QA thực tế 10 mục trên macOS và chạy kiểm tra `git diff` toàn bộ các thư mục Windows/Linux/Core/Rendering/Packaging.
- Ghi chú nhỏ từ log runtime macOS: hotkey mặc định `PrintScreen` không có trên bàn phím Mac chuẩn; `SMAppService.unregister failed (code -2)` xuất hiện nhẹ khi chưa bật launch-at-login.
