# F-Shot macOS Progress — Sub-Phase 4: Packaging, Signing, CI & Final QA

- **Trạng thái:** IN PROGRESS (5 / 6 tasks)
- **File tổng quan:** [03_00_MacOS_Progress_Overview.md](file:///Users/lmo1720/Self-App/FShot/docs/3.Progress/phaseMacOS/03_00_MacOS_Progress_Overview.md)
- **Phạm vi tuyệt đối:** Chỉ tạo/sửa trong `packaging/macos/` và workflow mới `.github/workflows/macos-build.yml`. **Không chạm** `FShot.Packaging/`, `packaging/linux/`, `ci.yml`, `release.yml`.
- **Mục tiêu nghiệm thu Sub-Phase 4:** Đóng gói được `FShot.app` và `.dmg` cho `osx-arm64` / `osx-x64`, có quy trình ký & notarize, CI macOS chạy xanh, và xác nhận zero-regression Windows/Linux.

> **Lưu ý:** Mỗi task được chia nhỏ để hoàn thành gọn trong **1 session**.

---

## Checklist Chi tiết (1 Task = 1 Session)

### `PM4.01` — Bộ tài sản `packaging/macos/` (`Info.plist.template`, `entitlements.plist`, `AppIcon.icns`)
- **Thiết kế liên kết:**
  - [04_01_AppBundleSigningAndDistribution.md](file:///Users/lmo1720/Self-App/FShot/docs/2.Design/Phase3/04_MacOS_Packaging_And_CI/04_01_AppBundleSigningAndDistribution.md) (mục 1–2, 4.1)
- **Checklist:**
  - [x] Tạo `packaging/macos/Info.plist.template` với `CFBundleIdentifier = org.fshot.FShot`, `LSMinimumSystemVersion = 12.3`, `NSHighResolutionCapable = true`, `LSUIElement = true`, `NSScreenCaptureUsageDescription`.
  - [x] Tạo `packaging/macos/entitlements.plist` tối thiểu cho .NET 8 Hardened Runtime (`allow-jit`, `allow-unsigned-executable-memory`, `disable-library-validation` nếu cần).
  - [x] Sinh `packaging/macos/assets/AppIcon.icns` từ icon gốc trong `assets/icons/` (đủ kích cỡ `16x16` → `512x512@2x`).

---

### `PM4.02` — Script `build-app.sh` lắp ráp `FShot.app` self-contained
- **Thiết kế liên kết:**
  - [04_01_AppBundleSigningAndDistribution.md](file:///Users/lmo1720/Self-App/FShot/docs/2.Design/Phase3/04_MacOS_Packaging_And_CI/04_01_AppBundleSigningAndDistribution.md) (mục 2–3)
- **Checklist:**
  - [x] Nhận tham số kiến trúc (`osx-arm64` / `osx-x64`) và version.
  - [x] Biên dịch `libfshot_macos.dylib` đúng arch, chạy `dotnet publish src/FShot.UI/FShot.UI.fsproj -f net8.0 -c Release -r <rid> --self-contained true`.
  - [x] Lắp ráp `FShot.app/Contents/{Info.plist, MacOS/, Resources/AppIcon.icns}`, đặt quyền thực thi chuẩn và điền version động vào `Info.plist`.
  - [ ] Verify chạy trực tiếp `open FShot.app` mở menu bar icon & `--version` khớp version release *(đã verify `--version` → `FShot 1.0.2`; còn `open FShot.app` kiểm tra GUI thực tế trên máy người dùng)*.

---

### `PM4.03` — Script `build-dmg.sh` đóng gói file cài đặt `.dmg`
- **Thiết kế liên kết:**
  - [04_01_AppBundleSigningAndDistribution.md](file:///Users/lmo1720/Self-App/FShot/docs/2.Design/Phase3/04_MacOS_Packaging_And_CI/04_01_AppBundleSigningAndDistribution.md) (mục 1, 4.2)
- **Checklist:**
  - [x] Dùng `hdiutil` tạo file `FShot-<ver>-<arch>.dmg` có `FShot.app` và symlink `/Applications` để kéo-thả cài đặt dễ dàng.
  - [x] Xuất artifact ra thư mục **không nằm trong `.gitignore`** (áp dụng bài học Linux CI).
  - [x] Verify mount `.dmg`, kiểm tra symlink `/Applications` và chạy `FShot.UI --version` trực tiếp từ volume mount *(kéo-thả GUI vào `/Applications` kiểm chứng bổ sung trong `PM4.06`)*.

---

### `PM4.04` — Script `sign-and-notarize.sh` (Inside-out Signing, Hardened Runtime & Notarization)
- **Thiết kế liên kết:**
  - [04_01_AppBundleSigningAndDistribution.md](file:///Users/lmo1720/Self-App/FShot/docs/2.Design/Phase3/04_MacOS_Packaging_And_CI/04_01_AppBundleSigningAndDistribution.md) (mục 4.2)
- **Checklist:**
  - [x] Ký inside-out: toàn bộ `.dylib` & binary phụ → `FShot.app` (`--options runtime --entitlements ... --timestamp`) → file `.dmg`.
  - [x] Gửi notarization qua `xcrun notarytool submit --wait` và staple offline bằng `xcrun stapler staple`.
  - [x] Hỗ trợ chế độ ad-hoc dry-run cho developer chưa có Apple Developer ID.

---

### `PM4.05` — Thiết lập GitHub Actions `.github/workflows/macos-build.yml`
- **Thiết kế liên kết:**
  - [04_01_AppBundleSigningAndDistribution.md](file:///Users/lmo1720/Self-App/FShot/docs/2.Design/Phase3/04_MacOS_Packaging_And_CI/04_01_AppBundleSigningAndDistribution.md) (mục 5)
- **Checklist:**
  - [x] Tạo workflow tách riêng chạy trên `macos-latest` (không sửa `ci.yml` / `release.yml` hiện có).
  - [x] Build + chạy `dotnet test FShot.MacOS.slnf -c Release`.
  - [x] Build `libfshot_macos.dylib`, đóng gói `.app`/`.dmg` và upload artifact; bước signing/notarization chỉ chạy khi secrets Apple được cấu hình.

---

### `PM4.06` — Ma trận QA trên macOS thực tế & Chốt Zero-Regression Windows/Linux
- **Thiết kế liên kết:**
  - [04_02_ExecutionPlanAndTesting.md](file:///Users/lmo1720/Self-App/FShot/docs/2.Design/Phase3/04_MacOS_Packaging_And_CI/04_02_ExecutionPlanAndTesting.md) (mục 2–3)
- **Checklist:**
  - [ ] Hoàn thành toàn bộ 10 dòng kiểm thử macOS (TCC ✅ đã verify local; còn lại: Mixed-DPI/negative `X`, `Display P3`, Fullscreen Space, Notch, Auto-hide Menu bar/Dock, Clipboard one-shot, Socket path > 90 ký tự, Carbon Hotkeys, Font `vi`/`ja` — cần người dùng test trên phần cứng thực tế).
  - [x] Xác nhận checklist bảo toàn Windows & Linux (đã chạy `git diff --stat ac64a70..HEAD` + working tree):
    - [x] `git diff src/FShot.Platform.Win32/` rỗng.
    - [x] `git diff src/FShot.Platform.Linux/` rỗng.
    - [x] `git diff src/FShot.Core/ src/FShot.Rendering.Skia/ src/FShot.Platform.Abstractions/ src/FShot.Platform.Common/` rỗng.
    - [x] `git diff FShot.Packaging/ packaging/linux/` rỗng.
    - [x] `git diff .github/workflows/ci.yml .github/workflows/release.yml` rỗng.
    - [x] `git diff src/FShot.UI/` rỗng trong toàn bộ Sub-Phase 4.
    - [ ] CI Windows và Linux tiếp tục pass nguyên trạng *(xác nhận trên GitHub Actions sau khi push)*.
