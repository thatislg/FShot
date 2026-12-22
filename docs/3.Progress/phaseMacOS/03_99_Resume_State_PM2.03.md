# Resume State — `PM2.03` (Sub-Phase 2: 3/9 DONE)

---

## Thông tin Session

- **Task vừa hoàn thành:** `PM2.03` — Triển khai `MacPlatformPaths` (`~/Library/...`, `$TMPDIR/fshot` / `/tmp/fshot-<uid>`, `~/Pictures`, `~/.config/flameshot/flameshot.ini`).
- **Trạng thái:** `DONE` (**Sub-Phase 2: 3 / 9 — Tổng tiến độ: 8 / 29 (28%)**)
- **Task tiếp theo:** `PM2.04` — Triển khai `MacPackageInfo` (`MacAppBundle` / `Unpackaged`, `IsSandboxed`, đọc `CFBundleShortVersionString`).
- **Tài liệu thiết kế cần đọc ở session mới:**
  - [01_03_PathsIpcStartupAndSystemServices.md](file:///Users/lmo1720/Self-App/FShot/docs/2.Design/Phase3/01_Platform_MacOS_Core/01_03_PathsIpcStartupAndSystemServices.md) (mục 1.2)

---

## Tóm tắt Thay đổi

- **Files mới tạo:**
  - [MacPlatformPaths.fs](file:///Users/lmo1720/Self-App/FShot/src/FShot.Platform.MacOS/Paths/MacPlatformPaths.fs) (`MacPathResolution`, `MacPlatformPaths`, P/Invoke `geteuid` từ `/usr/lib/libSystem.B.dylib`).
  - [MacPlatformPathsTests.fs](file:///Users/lmo1720/Self-App/FShot/tests/FShot.Platform.MacOS.Tests/MacPlatformPathsTests.fs) (test đường dẫn chuẩn macOS, fallback `/tmp/fshot-<uid>`, không phụ thuộc cwd).
  - [03_99_Resume_State_PM2.03.md](file:///Users/lmo1720/Self-App/FShot/docs/3.Progress/phaseMacOS/03_99_Resume_State_PM2.03.md).
- **Files hiện hữu đã sửa (đúng scope):**
  - [FShot.Platform.MacOS.fsproj](file:///Users/lmo1720/Self-App/FShot/src/FShot.Platform.MacOS/FShot.Platform.MacOS.fsproj): thêm `Compile Paths\MacPlatformPaths.fs`.
  - [MacPlatformServicesFactory.fs](file:///Users/lmo1720/Self-App/FShot/src/FShot.Platform.MacOS/MacPlatformServicesFactory.fs): nối `Paths = MacPlatformPaths() :> IPlatformPaths`.
  - [FShot.Platform.MacOS.Tests.fsproj](file:///Users/lmo1720/Self-App/FShot/tests/FShot.Platform.MacOS.Tests/FShot.Platform.MacOS.Tests.fsproj): thêm `Compile MacPlatformPathsTests.fs`.
  - [03_00_MacOS_Progress_Overview.md](file:///Users/lmo1720/Self-App/FShot/docs/3.Progress/phaseMacOS/03_00_MacOS_Progress_Overview.md) & [03_20_SubPhase2_MacOS_Core_Services_Progress.md](file:///Users/lmo1720/Self-App/FShot/docs/3.Progress/phaseMacOS/03_20_SubPhase2_MacOS_Core_Services_Progress.md).
- **Kiểm tra Zero-Regression Windows/Linux:**
  - `git diff --stat src/FShot.Platform.Win32/ src/FShot.Platform.Linux/ src/FShot.Core/ src/FShot.Rendering.Skia/ src/FShot.Platform.Abstractions/ src/FShot.Platform.Common/` → **rỗng**.

---

## Kết quả Build & Test

- `/Users/lmo1720/.dotnet/dotnet test tests/FShot.Platform.MacOS.Tests/FShot.Platform.MacOS.Tests.fsproj --no-restore` → **PASS (`24 / 24` tests, `0` failed, 35 ms)**.
