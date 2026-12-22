# Resume State — `PM1.01`

---

## Thông tin Session

- **Task vừa thực hiện:** `PM1.01` — Khởi tạo project khung `FShot.Platform.MacOS` (`net8.0`) và `MacBootstrapStub`
- **Trạng thái:** `DONE` (Đã cài `.NET SDK 8.0.425` vào `~/.dotnet` và nghiệm thu `dotnet build` xanh 0 warning / 0 error)
- **Task tiếp theo:**
  1. Xác nhận build `PM1.01` sau khi có `.NET 8.0.425` SDK (hoặc quyết định cách xử lý `global.json` từ phía bạn).
  2. Chuyển sang `PM1.02` — Tạo `FShot.MacOS.slnf` và mở nhánh `IsOSPlatform('OSX')` trong `FShot.UI.fsproj`.
- **Tài liệu thiết kế cần đọc ở session mới:**
  - [03_02_MinimalUiAndBuildIntegration.md](file:///Users/lmo1720/Self-App/FShot/docs/2.Design/Phase3/03_MacOS_Hotkeys_And_UI_Adaptation/03_02_MinimalUiAndBuildIntegration.md)
  - [03_10_SubPhase1_Foundation_And_Build_Progress.md](file:///Users/lmo1720/Self-App/FShot/docs/3.Progress/phaseMacOS/03_10_SubPhase1_Foundation_And_Build_Progress.md)

---

## Tóm tắt Thay đổi

- **Files mới tạo:**
  - [FShot.Platform.MacOS.fsproj](file:///Users/lmo1720/Self-App/FShot/src/FShot.Platform.MacOS/FShot.Platform.MacOS.fsproj) (`net8.0`, `GenerateDocumentationFile=true`, `RuntimeIdentifiers=osx-x64;osx-arm64`, tham chiếu `FShot.Core`, `FShot.Platform.Abstractions`, `FShot.Platform.Common`).
  - [MacBootstrapStub.fs](file:///Users/lmo1720/Self-App/FShot/src/FShot.Platform.MacOS/MacBootstrapStub.fs) (stub đầy đủ `PlatformServices`, `OsKind.MacOS`, `DisplayServerKind.Quartz`, đường dẫn macOS `~/Library/...`, `StubCaptureService` từ `Common`).
  - [MacPlatformServicesFactory.fs](file:///Users/lmo1720/Self-App/FShot/src/FShot.Platform.MacOS/MacPlatformServicesFactory.fs) (`create : INotificationService -> PlatformServices`, ủy quyền cho `MacBootstrapStub.create`).
  - [03_99_Resume_State_PM1.01.md](file:///Users/lmo1720/Self-App/FShot/docs/3.Progress/phaseMacOS/03_99_Resume_State_PM1.01.md) (file bàn giao này).
- **Files hiện hữu đã sửa:**
  - [03_00_MacOS_Progress_Overview.md](file:///Users/lmo1720/Self-App/FShot/docs/3.Progress/phaseMacOS/03_00_MacOS_Progress_Overview.md) (cập nhật trạng thái Sub-Phase 1 & `PM1.01`).
  - [03_10_SubPhase1_Foundation_And_Build_Progress.md](file:///Users/lmo1720/Self-App/FShot/docs/3.Progress/phaseMacOS/03_10_SubPhase1_Foundation_And_Build_Progress.md) (đánh dấu 3/3 checklist tạo code và ghi chú lỗi SDK).
- **Kiểm tra Zero-Regression Windows/Linux:**
  - `git diff src/FShot.Platform.Win32/ src/FShot.Platform.Linux/ src/FShot.Core/ src/FShot.Rendering.Skia/ src/FShot.Platform.Abstractions/ src/FShot.Platform.Common/` → **rỗng** (không sửa đổi bất kỳ project cũ nào).
  - Không sửa `global.json`.

---

## Kết quả Build & Test

- Lệnh đã chạy: `/Users/lmo1720/.dotnet/dotnet build src/FShot.Platform.MacOS/FShot.Platform.MacOS.fsproj`
- Kết quả: **PASS** — `Build succeeded. 0 Warning(s), 0 Error(s)` (16.97s).
- `git status -s`: chỉ có thư mục mới `src/FShot.Platform.MacOS/` và các thư mục `docs/{1.Investigation,2.Design,3.Progress}/...`.

---

## Vấn đề Còn Tồn / Quyết định Cần Nhớ Cho Session Sau

- **Blocker môi trường:** Cần cài `.NET 8.0.425` SDK trên máy Mac (hoặc nếu bạn chấp nhận thay đổi `global.json`, hãy xác nhận riêng vì `global.json` nằm ngoài scope `PM1.01` và ảnh hưởng cả Windows/Linux).
- Sau khi `dotnet build src/FShot.Platform.MacOS/FShot.Platform.MacOS.fsproj` pass 0 lỗi, đánh dấu `[x]` hoàn tất `PM1.01` và bắt đầu `PM1.02`.
- `MacBootstrapStub.fs` dùng `DisplayVersion = "1.0.2"` đồng bộ với `LinuxBootstrapStub.fs`; `PM2.04` sẽ thay bằng `MacPackageInfo` đọc từ `CFBundleShortVersionString`.
