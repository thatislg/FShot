# Resume State — `PM4.01`

---

## Thông tin Session

- **Task vừa hoàn thành:** `PM4.01` — Bộ tài sản `packaging/macos/` (`Info.plist.template`, `entitlements.plist`, `AppIcon.icns`).
- **Trạng thái:** `DONE` (**Sub-Phase 4: 1 / 6 — Tổng tiến độ: 24 / 29 (83%)**)
- **Task tiếp theo:** `PM4.02` — Viết script `packaging/macos/build-app.sh` lắp ráp `FShot.app` self-contained (`osx-arm64` / `osx-x64`).
- **Tài liệu thiết kế cần đọc ở session mới:**
  - [04_01_AppBundleSigningAndDistribution.md](file:///Users/lmo1720/Self-App/FShot/docs/2.Design/Phase3/04_MacOS_Packaging_And_CI/04_01_AppBundleSigningAndDistribution.md) (mục 2–3)
  - [03_40_SubPhase4_Packaging_Signing_CI_Progress.md](file:///Users/lmo1720/Self-App/FShot/docs/3.Progress/phaseMacOS/03_40_SubPhase4_Packaging_Signing_CI_Progress.md)

---

## Tóm tắt Thay đổi

- **Files mới tạo:**
  - [Info.plist.template](file:///Users/lmo1720/Self-App/FShot/packaging/macos/Info.plist.template): `CFBundleIdentifier = org.fshot.FShot`, `CFBundleName`/`CFBundleDisplayName = F-Shot`, `CFBundleExecutable = FShot.UI`, `CFBundleIconFile = AppIcon`, `CFBundleShortVersionString = {{VERSION}}`, `CFBundleVersion = {{BUILD_VERSION}}`, `CFBundlePackageType = APPL`, `LSMinimumSystemVersion = 12.3`, `NSHighResolutionCapable = true`, `LSUIElement = true`, `NSSupportsAutomaticGraphicsSwitching = true`, `NSPrincipalClass = NSApplication`, `NSScreenCaptureUsageDescription`.
  - [entitlements.plist](file:///Users/lmo1720/Self-App/FShot/packaging/macos/entitlements.plist): `com.apple.security.cs.allow-jit`, `com.apple.security.cs.allow-unsigned-executable-memory`, `com.apple.security.cs.disable-library-validation`.
  - [AppIcon.icns](file:///Users/lmo1720/Self-App/FShot/packaging/macos/assets/AppIcon.icns): 204,735 bytes, sinh từ [FShot-AppIcon-1024.png](file:///Users/lmo1720/Self-App/FShot/assets/icons/FShot-AppIcon-1024.png) với đầy đủ 11 chunks PNG (`icp4` 16×16 → `ic10` 1024×1024, gồm các biến thể `@2x`: `ic11`, `ic12`, `ic13`, `ic14`).
  - [03_99_Resume_State_PM4.01.md](file:///Users/lmo1720/Self-App/FShot/docs/3.Progress/phaseMacOS/03_99_Resume_State_PM4.01.md).
- **Files hiện hữu đã sửa (đúng scope):**
  - [03_00_MacOS_Progress_Overview.md](file:///Users/lmo1720/Self-App/FShot/docs/3.Progress/phaseMacOS/03_00_MacOS_Progress_Overview.md)
  - [03_40_SubPhase4_Packaging_Signing_CI_Progress.md](file:///Users/lmo1720/Self-App/FShot/docs/3.Progress/phaseMacOS/03_40_SubPhase4_Packaging_Signing_CI_Progress.md)
- **Kiểm tra Zero-Regression Windows/Linux:**
  - Chỉ tạo/sửa trong `packaging/macos/` và `docs/3.Progress/phaseMacOS/`. Không chạm mã nguồn hay đóng gói Windows/Linux.

---

## Kết quả Verify

- `plutil -lint packaging/macos/Info.plist.template packaging/macos/entitlements.plist` → **OK** (cả 2 file).
- `file packaging/macos/assets/AppIcon.icns` → `Mac OS X icon, 204735 bytes, "icp4" type`.
- Kiểm tra cấu trúc nhị phân `.icns` bằng Python → **PASS** (`icp4=16x16`, `icp5=32x32`, `icp6=64x64`, `ic07=128x128`, `ic08=256x256`, `ic09=512x512`, `ic10=1024x1024`, `ic11=32x32`, `ic12=64x64`, `ic13=256x256`, `ic14=512x512`).
- Lưu ý kỹ thuật: trong sandbox, `iconutil` và `sips -s format icns` lỗi do không ghi được temp file dưới `/var/folders/...`, nên đã dùng `sips -z` resize PNG + đóng gói trực tiếp container `.icns` bằng Python `struct` (PNG chunks chuẩn Apple).

---

## Quyết định / Lưu ý Cho `PM4.02`

- `Info.plist.template` dùng placeholder `{{VERSION}}` và `{{BUILD_VERSION}}` để `build-app.sh` thay thế động khi lắp ráp `FShot.app/Contents/Info.plist`.
- `CFBundleExecutable` đặt là `FShot.UI` khớp với output binary của `src/FShot.UI/FShot.UI.fsproj`.
