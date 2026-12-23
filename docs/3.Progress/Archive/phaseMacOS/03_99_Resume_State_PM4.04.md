# Resume State — `PM4.04`

---

## Thông tin Session

- **Task vừa hoàn thành:** `PM4.04` — Script `packaging/macos/sign-and-notarize.sh` (inside-out `codesign`, Hardened Runtime, `notarytool`, `stapler`, kèm `--ad-hoc` dry-run).
- **Trạng thái:** `DONE` (**Sub-Phase 4: 4 / 6 — Tổng tiến độ: 27 / 29 (93%)**)
- **Task tiếp theo:** `PM4.05` — Thiết lập workflow GitHub Actions tách riêng `.github/workflows/macos-build.yml` (`macos-latest`).
- **Tài liệu thiết kế cần đọc ở session mới:**
  - [04_01_AppBundleSigningAndDistribution.md](file:///Users/lmo1720/Self-App/FShot/docs/2.Design/Phase3/04_MacOS_Packaging_And_CI/04_01_AppBundleSigningAndDistribution.md) (mục 5)
  - [03_40_SubPhase4_Packaging_Signing_CI_Progress.md](file:///Users/lmo1720/Self-App/FShot/docs/3.Progress/phaseMacOS/03_40_SubPhase4_Packaging_Signing_CI_Progress.md)

---

## Tóm tắt Thay đổi

- **Files mới tạo:**
  - [sign-and-notarize.sh](file:///Users/lmo1720/Self-App/FShot/packaging/macos/sign-and-notarize.sh): ký inside-out toàn bộ `*.dylib`/`*.so`, Mach-O phụ (`createdump`), managed `.dll`/metadata (`.json`) trong `Contents/MacOS/` → ký `FShot.app` (`--options runtime --entitlements entitlements.plist --timestamp`) → verify `--deep --strict` → ký `.dmg` → gửi `xcrun notarytool submit --wait` (hỗ trợ `NOTARY_PROFILE` hoặc `APPLE_ID` + `APPLE_TEAM_ID` + `APPLE_APP_PASSWORD`) → `xcrun stapler staple` & `validate`. Hỗ trợ `--ad-hoc` và `--skip-notarize`.
  - [03_99_Resume_State_PM4.04.md](file:///Users/lmo1720/Self-App/FShot/docs/3.Progress/phaseMacOS/03_99_Resume_State_PM4.04.md).
- **Files hiện hữu đã sửa (đúng scope):**
  - [build-app.sh](file:///Users/lmo1720/Self-App/FShot/packaging/macos/build-app.sh): loại bỏ `*.pdb` và `*.xml` khỏi `Contents/MacOS/` khi đóng gói Release `.app`.
  - [03_00_MacOS_Progress_Overview.md](file:///Users/lmo1720/Self-App/FShot/docs/3.Progress/phaseMacOS/03_00_MacOS_Progress_Overview.md)
  - [03_40_SubPhase4_Packaging_Signing_CI_Progress.md](file:///Users/lmo1720/Self-App/FShot/docs/3.Progress/phaseMacOS/03_40_SubPhase4_Packaging_Signing_CI_Progress.md)
- **Kiểm tra Zero-Regression Windows/Linux:**
  - Chỉ tạo/sửa trong `packaging/macos/` và `docs/3.Progress/phaseMacOS/`.

---

## Kết quả Verify

- `bash -n packaging/macos/sign-and-notarize.sh` → **PASS**.
- `bash packaging/macos/sign-and-notarize.sh --ad-hoc --app packaging/macos/out/FShot.app --dmg packaging/macos/out/FShot-1.0.2-arm64.dmg` → **PASS (exit 0)**:
  - Đã ký toàn bộ 17 `.dylib`, `createdump`, và các file managed `.dll`/`.json`/metadata.
  - `codesign --verify --deep --strict --verbose=2 packaging/macos/out/FShot.app` → **`valid on disk`, `satisfies its Designated Requirement`**.
  - `codesign --verify --verbose=2 packaging/macos/out/FShot-1.0.2-arm64.dmg` → **`valid on disk`, `satisfies its Designated Requirement`**.
- `packaging/macos/out/FShot.app/Contents/MacOS/FShot.UI --version` (sau khi ký Hardened Runtime) → **`FShot 1.0.2`**.

---

## Quyết định / Lưu ý Cho `PM4.05`

- Lưu ý trong `.github/workflows/macos-build.yml`: thứ tự đóng gói chuẩn khi có Apple Developer ID là `build-app.sh` → `sign-and-notarize.sh --app ... --skip-notarize` → `build-dmg.sh` → ký/notarize/staple `.dmg` (hoặc chạy `build-app.sh` → `build-dmg.sh` khi chưa có secrets).
