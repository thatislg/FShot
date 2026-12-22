# Resume State — `PM2.05` (Sub-Phase 2: 5/9 DONE)

---

## Thông tin Session

- **Task vừa hoàn thành:** `PM2.05` — Triển khai `MacSingleInstanceService` (Unix Domain Socket, giới hạn `sun_path` ≤ 104 byte, quyền `0700`/`0600`, stale socket recovery).
- **Trạng thái:** `DONE` (**Sub-Phase 2: 5 / 9 — Tổng tiến độ: 10 / 29 (34%)**)
- **Task tiếp theo:** `PM2.06` — Triển khai `MacStartupService` (`SMAppService.mainApp` cho macOS 13+ `.app`, fallback `LaunchAgents` plist).
- **Tài liệu thiết kế cần đọc ở session mới:**
  - [01_03_PathsIpcStartupAndSystemServices.md](file:///Users/lmo1720/Self-App/FShot/docs/2.Design/Phase3/01_Platform_MacOS_Core/01_03_PathsIpcStartupAndSystemServices.md) (mục 3)

---

## Tóm tắt Thay đổi

- **Files mới tạo:**
  - [MacSingleInstanceService.fs](file:///Users/lmo1720/Self-App/FShot/src/FShot.Platform.MacOS/Lifecycle/MacSingleInstanceService.fs) (`MacSingleInstancePaths`, `MacSingleInstanceService`: fallback `/tmp/fshot-<uid>.sock` khi > 96 byte UTF-8, `chmod 0700/0600`, tránh `chmod /tmp`, JSON `IpcMessage` + `WorkingDirectory`, recovery stale socket, cleanup `SIGTERM`/`SIGINT`/`Dispose`).
  - [MacSingleInstanceServiceTests.fs](file:///Users/lmo1720/Self-App/FShot/tests/FShot.Platform.MacOS.Tests/MacSingleInstanceServiceTests.fs) (test forward 2 instance, quyền `0700`/`0600`, `--allow-multiple`, stale socket recovery thực tế, fallback `$TMPDIR` > 100 byte).
  - [03_99_Resume_State_PM2.05.md](file:///Users/lmo1720/Self-App/FShot/docs/3.Progress/phaseMacOS/03_99_Resume_State_PM2.05.md).
- **Files hiện hữu đã sửa (đúng scope):**
  - [FShot.Platform.MacOS.fsproj](file:///Users/lmo1720/Self-App/FShot/src/FShot.Platform.MacOS/FShot.Platform.MacOS.fsproj): thêm `Compile Lifecycle\MacSingleInstanceService.fs`.
  - [MacPlatformServicesFactory.fs](file:///Users/lmo1720/Self-App/FShot/src/FShot.Platform.MacOS/MacPlatformServicesFactory.fs): nối `SingleInstance = new MacSingleInstanceService(paths.RuntimeDir) :> ISingleInstanceService`.
  - [FShot.Platform.MacOS.Tests.fsproj](file:///Users/lmo1720/Self-App/FShot/tests/FShot.Platform.MacOS.Tests/FShot.Platform.MacOS.Tests.fsproj): thêm `Compile MacSingleInstanceServiceTests.fs`.
  - [03_00_MacOS_Progress_Overview.md](file:///Users/lmo1720/Self-App/FShot/docs/3.Progress/phaseMacOS/03_00_MacOS_Progress_Overview.md) & [03_20_SubPhase2_MacOS_Core_Services_Progress.md](file:///Users/lmo1720/Self-App/FShot/docs/3.Progress/phaseMacOS/03_20_SubPhase2_MacOS_Core_Services_Progress.md).
- **Kiểm tra Zero-Regression Windows/Linux:**
  - `git diff --stat src/FShot.Platform.Win32/ src/FShot.Platform.Linux/ src/FShot.Core/ src/FShot.Rendering.Skia/ src/FShot.Platform.Abstractions/ src/FShot.Platform.Common/` → **rỗng**.

---

## Kết quả Build & Test

- `/Users/lmo1720/.dotnet/dotnet test tests/FShot.Platform.MacOS.Tests/FShot.Platform.MacOS.Tests.fsproj --no-restore` → **PASS (`33 / 33` tests, `0` failed, 55 ms, 0 warnings)**.
