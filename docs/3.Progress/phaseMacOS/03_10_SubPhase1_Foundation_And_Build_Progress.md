# F-Shot macOS Progress — Sub-Phase 1: Foundation, Build & Native Shim PoC

- **Trạng thái:** **DONE (5 / 5 tasks — 100%)**
- **File tổng quan:** [03_00_MacOS_Progress_Overview.md](file:///Users/lmo1720/Self-App/FShot/docs/3.Progress/phaseMacOS/03_00_MacOS_Progress_Overview.md)
- **Mục tiêu nghiệm thu Sub-Phase 1:** `FShot.Platform.MacOS` biên dịch độc lập, `FShot.UI` mở được cửa sổ trên macOS bằng nhánh `MACOS` tối thiểu, test project chạy xanh, và native shim `libfshot_macos.dylib` nạp thử thành công từ .NET 8 — **0 dòng sửa đổi** trong `Win32`/`Linux`/`Core`/`Abstractions`/`Common`.

> **Lưu ý:** Mỗi task dưới đây được thiết kế gọn cho **1 session làm việc**.

---

## Checklist Chi tiết (1 Task = 1 Session)

### `PM1.01` — Khởi tạo project khung `FShot.Platform.MacOS` (`net8.0`) và `MacBootstrapStub`
- **Thiết kế liên kết:**
  - [01_01_OverviewAndInheritancePolicy.md](file:///Users/lmo1720/Self-App/FShot/docs/2.Design/Phase3/01_Platform_MacOS_Core/01_01_OverviewAndInheritancePolicy.md)
- **Phạm vi file:** Chỉ tạo mới trong `src/FShot.Platform.MacOS/`.
- **Checklist:**
  - [x] Tạo `src/FShot.Platform.MacOS/FShot.Platform.MacOS.fsproj` (`TargetFramework = net8.0`, tham chiếu `FShot.Core`, `FShot.Platform.Abstractions`, `FShot.Platform.Common`).
  - [x] Tạo `MacBootstrapStub.fs` (stub các interface trong `PlatformServices` trả giá trị an toàn / `StubCaptureService` từ `Common` để thông luồng biên dịch sớm).
  - [x] Tạo `MacPlatformServicesFactory.fs` trả về `PlatformServices` hoàn chỉnh (bản stub ban đầu).
- **Nghiệm thu:** **PASS** — `/Users/lmo1720/.dotnet/dotnet build src/FShot.Platform.MacOS/FShot.Platform.MacOS.fsproj` (`0 Warning(s), 0 Error(s)`). `git diff` không chạm bất kỳ project cũ nào. Xem [03_99_Resume_State_PM1.01.md](file:///Users/lmo1720/Self-App/FShot/docs/3.Progress/phaseMacOS/03_99_Resume_State_PM1.01.md).

---

### `PM1.02` — Tạo `FShot.MacOS.slnf` và mở nhánh `IsOSPlatform('OSX')` trong `FShot.UI.fsproj`
- **Thiết kế liên kết:**
  - [03_02_MinimalUiAndBuildIntegration.md](file:///Users/lmo1720/Self-App/FShot/docs/2.Design/Phase3/03_MacOS_Hotkeys_And_UI_Adaptation/03_02_MinimalUiAndBuildIntegration.md)
- **Phạm vi file:** Tạo mới `FShot.MacOS.slnf`; chỉ **thêm** nhánh điều kiện `OSX` trong [FShot.UI.fsproj](file:///Users/lmo1720/Self-App/FShot/src/FShot.UI/FShot.UI.fsproj).
- **Checklist:**
  - [x] Tạo `FShot.MacOS.slnf` lọc gồm `FShot.Core`, `FShot.Rendering.Skia`, `FShot.Platform.Abstractions`, `FShot.Platform.Common`, `FShot.Platform.MacOS`, `FShot.UI` và các project test tương thích (loại trừ `Win32`, `Linux`, `Packaging`). (Đồng thời đăng ký `FShot.Platform.MacOS` vào `FShot.sln` để `.slnf` tham chiếu hợp lệ.)
  - [x] Trong `src/FShot.UI/FShot.UI.fsproj`: bổ sung điều kiện `IsOSPlatform('OSX')` với `OutputType = Exe`, `TargetFramework = net8.0`, `DefineConstants` thêm `MACOS`, `RuntimeIdentifiers` bổ sung `osx-x64;osx-arm64`, và `ProjectReference` tới `FShot.Platform.MacOS`.
  - [x] Kiểm tra kỹ không sửa đổi bất kỳ dòng điều kiện nào của `Windows` hoặc `Linux` (`git diff` chỉ có `+7/-0` dòng).
- **Nghiệm thu:** **PASS** — `/Users/lmo1720/.dotnet/dotnet restore FShot.MacOS.slnf` (9/9 project restore thành công, đã bổ sung 1 dòng `IsOSPlatform('OSX') -> net8.0` trong `tests/FShot.UI.Tests/FShot.UI.Tests.fsproj` để tránh lỗi `Invalid framework identifier ''`). Diff chỉ có dòng bổ sung cho `OSX`. Xem [03_99_Resume_State_PM1.02.md](file:///Users/lmo1720/Self-App/FShot/docs/3.Progress/phaseMacOS/03_99_Resume_State_PM1.02.md).

---

### `PM1.03` — Nối Composition Root `#elif MACOS` tối thiểu trong `Program.fs`
- **Thiết kế liên kết:**
  - [03_02_MinimalUiAndBuildIntegration.md](file:///Users/lmo1720/Self-App/FShot/docs/2.Design/Phase3/03_MacOS_Hotkeys_And_UI_Adaptation/03_02_MinimalUiAndBuildIntegration.md)
  - [001_MacOS_Platform_Investigation.md](file:///Users/lmo1720/Self-App/FShot/docs/1.Investigation/Phase3/001_MacOS_Platform_Investigation.md) (PoC #1)
- **Phạm vi file:** Chỉ thêm nhánh `#elif MACOS` tại 2 vị trí điều kiện trong [Program.fs](file:///Users/lmo1720/Self-App/FShot/src/FShot.UI/Program.fs).
- **Checklist:**
  - [x] Đổi import đầu file và khối khởi tạo `App.Platform` sang nhánh điều kiện `#if WINDOWS ... #else #if MACOS ... #else ... #endif #endif` (F# không hỗ trợ `#elif`; giữ nguyên 100% nhánh Windows và Linux).
  - [x] Kiểm chứng `/Users/lmo1720/.dotnet/dotnet build FShot.MacOS.slnf --no-restore` pass **0 lỗi** (9/9 projects, chỉ có 1 warning cũ `FS0988` ở `FShot.UI.Tests/Program.fs`).
  - [x] Chạy thử `dotnet run --project src/FShot.UI --no-build -- --help` và `-- config` — stdout đúng và `SettingsWindow` mở/lưu config/đóng bình thường (exit code `0`).
- **Nghiệm thu:** **PASS** — CLI `--help` in đúng stdout và cửa sổ `SettingsWindow` mở/đóng sạch trên macOS `arm64`. Xem [03_99_Resume_State_PM1.03.md](file:///Users/lmo1720/Self-App/FShot/docs/3.Progress/phaseMacOS/03_99_Resume_State_PM1.03.md).

---

### `PM1.04` — Khởi tạo project kiểm thử `tests/FShot.Platform.MacOS.Tests`
- **Thiết kế liên kết:**
  - [04_02_ExecutionPlanAndTesting.md](file:///Users/lmo1720/Self-App/FShot/docs/2.Design/Phase3/04_MacOS_Packaging_And_CI/04_02_ExecutionPlanAndTesting.md)
- **Phạm vi file:** Tạo mới trong `tests/FShot.Platform.MacOS.Tests/` và thêm vào `FShot.MacOS.slnf`.
- **Checklist:**
  - [x] Tạo `tests/FShot.Platform.MacOS.Tests/FShot.Platform.MacOS.Tests.fsproj` (`net8.0`, xUnit, tham chiếu `FShot.Platform.MacOS`). (Đã đăng ký vào cả `FShot.sln` và `FShot.MacOS.slnf`.)
  - [x] Thêm `AssemblyInfo.fs` với `DisableTestParallelization = true` (theo bài học test biến môi trường từ Linux `PL3.05`).
  - [x] Viết 2 smoke test kiểm tra `MacPlatformServicesFactory.create()` trả `OsKind.MacOS`, `DisplayServerKind.Quartz` và các dịch vụ/đường dẫn `Library` hợp lệ.
- **Nghiệm thu:** **PASS** — `/Users/lmo1720/.dotnet/dotnet test FShot.MacOS.slnf` xanh **450 / 450 test** (`Core` 263, `Skia` 22, `UI` 163, `MacOS` 2). Xem [03_99_Resume_State_PM1.04.md](file:///Users/lmo1720/Self-App/FShot/docs/3.Progress/phaseMacOS/03_99_Resume_State_PM1.04.md).

---

### `PM1.05` — Dựng khung native shim `libfshot_macos.dylib` (C ABI) & PoC nạp từ .NET 8
- **Thiết kế liên kết:**
  - [01_01_OverviewAndInheritancePolicy.md](file:///Users/lmo1720/Self-App/FShot/docs/2.Design/Phase3/01_Platform_MacOS_Core/01_01_OverviewAndInheritancePolicy.md) (mục 4)
  - [001_MacOS_Platform_Investigation.md](file:///Users/lmo1720/Self-App/FShot/docs/1.Investigation/Phase3/001_MacOS_Platform_Investigation.md) (PoC #2)
- **Phạm vi file:** Tạo mới trong `src/FShot.Platform.MacOS/native/` và file P/Invoke `MacNative.fs`.
- **Checklist:**
  - [x] Tạo header/source Objective-C tối giản (`fshot_macos_shim.h` / `.m`) expose hàm C kiểm tra version (`fshot_macos_shim_version()` và `fshot_macos_shim_version_string()`).
  - [x] Viết script [build-shim.sh](file:///Users/lmo1720/Self-App/FShot/src/FShot.Platform.MacOS/native/build-shim.sh) compile `libfshot_macos.dylib` cho `host` / `arm64` / `x86_64` / `universal` (bằng Apple `clang` 21.0.0).
  - [x] Khai báo [MacNative.fs](file:///Users/lmo1720/Self-App/FShot/src/FShot.Platform.MacOS/MacNative.fs) P/Invoke và gọi thử trong [MacPlatformBootstrapTests.fs](file:///Users/lmo1720/Self-App/FShot/tests/FShot.Platform.MacOS.Tests/MacPlatformBootstrapTests.fs).
- **Nghiệm thu:** **PASS** — `FShot.Platform.MacOS.Tests` pass **3 / 3 test** (224 ms), gọi trực tiếp `libfshot_macos.dylib` qua P/Invoke trả `1` và `"1.0.0"`. Xem [03_99_Resume_State_PM1.05.md](file:///Users/lmo1720/Self-App/FShot/docs/3.Progress/phaseMacOS/03_99_Resume_State_PM1.05.md).
