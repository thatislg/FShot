# Resume State — `PM1.03`

---

## Thông tin Session

- **Task vừa hoàn thành:** `PM1.03` — Nối Composition Root macOS tối thiểu trong `Program.fs` (PoC #1)
- **Trạng thái:** `DONE`
- **Task tiếp theo:** `PM1.04` — Khởi tạo project kiểm thử `tests/FShot.Platform.MacOS.Tests` (tắt parallel, smoke test `OsKind.MacOS` & `DisplayServerKind.Quartz`) và thêm vào `FShot.sln` + `FShot.MacOS.slnf`.
- **Tài liệu thiết kế cần đọc ở session mới:**
  - [04_02_ExecutionPlanAndTesting.md](file:///Users/lmo1720/Self-App/FShot/docs/2.Design/Phase3/04_MacOS_Packaging_And_CI/04_02_ExecutionPlanAndTesting.md)
  - [03_10_SubPhase1_Foundation_And_Build_Progress.md](file:///Users/lmo1720/Self-App/FShot/docs/3.Progress/phaseMacOS/03_10_SubPhase1_Foundation_And_Build_Progress.md)

---

## Tóm tắt Thay đổi

- **Files hiện hữu đã sửa (đúng scope):**
  - [Program.fs](file:///Users/lmo1720/Self-App/FShot/src/FShot.UI/Program.fs) (`+8/-0` dòng): thêm nhánh `#if MACOS` lồng trong `#else` ở 2 vị trí (import `FShot.Platform.MacOS` và khởi tạo `App.Platform <- MacPlatformServicesFactory.create(new AvaloniaNotificationService())`). **Lưu ý F#:** preprocessor F# không hỗ trợ `#elif`, phải dùng `#else` + `#if MACOS` lồng nhau.
  - [03_00_MacOS_Progress_Overview.md](file:///Users/lmo1720/Self-App/FShot/docs/3.Progress/phaseMacOS/03_00_MacOS_Progress_Overview.md) và [03_10_SubPhase1_Foundation_And_Build_Progress.md](file:///Users/lmo1720/Self-App/FShot/docs/3.Progress/phaseMacOS/03_10_SubPhase1_Foundation_And_Build_Progress.md).
- **Files mới tạo:**
  - [03_99_Resume_State_PM1.03.md](file:///Users/lmo1720/Self-App/FShot/docs/3.Progress/phaseMacOS/03_99_Resume_State_PM1.03.md).
- **Kiểm tra Zero-Regression Windows/Linux:**
  - `git diff src/FShot.Platform.Win32/ src/FShot.Platform.Linux/ src/FShot.Core/ src/FShot.Rendering.Skia/ src/FShot.Platform.Abstractions/ src/FShot.Platform.Common/` → **rỗng**.
  - Nhánh `#if WINDOWS` và nhánh Linux trong `Program.fs` giữ nguyên 100%.

---

## Kết quả Build & Test

- `/Users/lmo1720/.dotnet/dotnet build FShot.MacOS.slnf --no-restore` → **PASS** (`0 Error(s)`, 1 warning cũ `FS0988` trong `tests/FShot.UI.Tests/Program.fs`).
- `/Users/lmo1720/.dotnet/dotnet run --project src/FShot.UI --no-build -- --help` → **PASS** (exit code `0`, in đúng usage CLI ra stdout).
- `/Users/lmo1720/.dotnet/dotnet run --project src/FShot.UI --no-build -- config` → **PASS** (exit code `0`; log `~/Library/Logs/FShot/FShot_Current.log` xác nhận `SettingsWindow` mở, lưu config và thoát sạch).

---

## Vấn đề Còn Tồn / Quyết định Cần Nhớ Cho Session Sau

- `.NET SDK 8.0.425` (`osx-arm64`) nằm tại `/Users/lmo1720/.dotnet/dotnet`.
- `FShot.UI` + Avalonia `12.1.2` + SkiaSharp native assets chạy tốt trên macOS `arm64` mà không cần thêm `SkiaSharp.NativeAssets.macOS` tường minh.
- Khi làm `PM1.04`, nhớ thêm `tests/FShot.Platform.MacOS.Tests/FShot.Platform.MacOS.Tests.fsproj` vào cả `FShot.sln` và `FShot.MacOS.slnf`.
