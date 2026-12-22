# Resume State — `PM4.02`

---

## Thông tin Session

- **Task vừa hoàn thành:** `PM4.02` — Script `packaging/macos/build-app.sh` lắp ráp `FShot.app` self-contained (`osx-arm64` / `osx-x64`).
- **Trạng thái:** `DONE` (**Sub-Phase 4: 2 / 6 — Tổng tiến độ: 25 / 29 (86%)**)
- **Task tiếp theo:** `PM4.03` — Viết script `packaging/macos/build-dmg.sh` đóng gói file cài đặt `.dmg` kéo-thả vào `/Applications`.
- **Tài liệu thiết kế cần đọc ở session mới:**
  - [04_01_AppBundleSigningAndDistribution.md](file:///Users/lmo1720/Self-App/FShot/docs/2.Design/Phase3/04_MacOS_Packaging_And_CI/04_01_AppBundleSigningAndDistribution.md) (mục 1, 4.2)
  - [03_40_SubPhase4_Packaging_Signing_CI_Progress.md](file:///Users/lmo1720/Self-App/FShot/docs/3.Progress/phaseMacOS/03_40_SubPhase4_Packaging_Signing_CI_Progress.md)

---

## Tóm tắt Thay đổi

- **Files mới tạo:**
  - [build-app.sh](file:///Users/lmo1720/Self-App/FShot/packaging/macos/build-app.sh): tự động nhận kiến trúc (`osx-arm64` / `osx-x64`, có mặc định theo host và hỗ trợ alias `arm64`/`x64`/`x86_64`), tự đọc `<Version>` từ `FShot.UI.fsproj`, biên dịch `libfshot_macos.dylib` qua `build-shim.sh`, chạy `dotnet publish` self-contained, lắp ráp `FShot.app/Contents/{Info.plist, MacOS/, Resources/}`, điền động `{{VERSION}}` và `{{BUILD_VERSION}}`, đặt quyền `0755`/`0644`, kiểm tra `plutil -lint`.
  - [03_99_Resume_State_PM4.02.md](file:///Users/lmo1720/Self-App/FShot/docs/3.Progress/phaseMacOS/03_99_Resume_State_PM4.02.md).
- **Files hiện hữu đã sửa (đúng scope):**
  - [03_00_MacOS_Progress_Overview.md](file:///Users/lmo1720/Self-App/FShot/docs/3.Progress/phaseMacOS/03_00_MacOS_Progress_Overview.md)
  - [03_40_SubPhase4_Packaging_Signing_CI_Progress.md](file:///Users/lmo1720/Self-App/FShot/docs/3.Progress/phaseMacOS/03_40_SubPhase4_Packaging_Signing_CI_Progress.md)
- **Kiểm tra Zero-Regression Windows/Linux:**
  - Không chạm `src/FShot.Platform.Win32/`, `src/FShot.Platform.Linux/`, `src/FShot.Core/`, `src/FShot.Rendering.Skia/`, `FShot.Packaging/`, `packaging/linux/`.

---

## Kết quả Verify

- `bash -n packaging/macos/build-app.sh` → **PASS**.
- `bash packaging/macos/build-app.sh osx-arm64` → **PASS (14 s, 0 warnings, 0 errors)**.
- Output: `packaging/macos/out/FShot.app` (**114 MB** self-contained).
  - `Contents/Info.plist`: **1,271 bytes** (`plutil -lint`: **OK**).
  - `Contents/MacOS/FShot.UI`: **104 KB** (`-rwxr-xr-x`), cùng 252 file runtime/managed/native.
  - `Contents/MacOS/libfshot_macos.dylib`: **85 KB** (`arm64`).
  - `Contents/Resources/AppIcon.icns`: **204,735 bytes** + `fshot-menubar-Template.{png,@2x.png,svg}`.
- `packaging/macos/out/FShot.app/Contents/MacOS/FShot.UI --version` → **`FShot 1.0.2`**.
- **Chưa verify thủ công:** `open packaging/macos/out/FShot.app` để xác nhận icon menu bar trên macOS UI thực tế (có thể chạy trực tiếp trên máy Mac hoặc gộp vào `PM4.06`).

---

## Quyết định / Lưu ý Cho `PM4.03`

- `packaging/macos/out/` **không** nằm trong `.gitignore` (áp dụng bài học Linux CI `6f81ffa` để `upload-artifact` không bỏ sót artifact). Lưu ý không `git add packaging/macos/out/`.
- `build-dmg.sh` có thể nhận mặc định `APP_DIR=packaging/macos/out/FShot.app` và xuất `packaging/macos/out/FShot-<ver>-<arch>.dmg`.
