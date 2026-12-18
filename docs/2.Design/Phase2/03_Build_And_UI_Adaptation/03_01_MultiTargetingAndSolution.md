# MultiTargetingAndSolution — Thiết kế Cấu trúc Build Đa nền tảng & Bảo toàn MSIX

> Tài liệu này thiết kế cấu hình MSBuild cho toàn bộ solution để biên dịch đồng thời bản **Windows Store (MSIX)** và bản **Linux (`linux-x64`, `linux-arm64`)** trên cả máy Windows lẫn máy Linux mà không xung đột NuGet restore hay `.wapproj`.

---

## 1. Thách thức của Cấu hình `.fsproj` Hiện tại

Qua kiểm tra `src/FShot.UI/FShot.UI.fsproj` và `src/FShot.Core/FShot.Core.fsproj`:
1. **`TargetFramework` khóa cứng Windows:** `FShot.UI.fsproj` và `FShot.UI.Tests.fsproj` đang đặt `<TargetFramework>net8.0-windows10.0.19041.0</TargetFramework>`. Trên máy Linux, .NET SDK không thể biên dịch target `net8.0-windows*` nếu thiếu `EnableWindowsTargeting`, và ngay cả khi biên dịch được thì cũng không thể chạy (`dotnet run` / `dotnet test`) trên Linux.
2. **`RuntimeIdentifiers` chỉ khai báo Windows:** Cả 4 project hiện tại đều ghi `<RuntimeIdentifiers>win-x64;win-arm64;win-x86</RuntimeIdentifiers>`, khiến lệnh `dotnet publish -r linux-x64` bị chặn hoặc thiếu tài sản native SkiaSharp/HarfBuzz cho Linux.
3. **Cơ chế đặc thù của `FShot.Packaging.wapproj`:** `FShot.UI.fsproj` đang chứa các khối `<Import>` bù `nuget.g.props` / `nuget.g.targets` và cố định `ProjectAssetsFile` để khắc phục lỗi `wappublish` không biên dịch XAML của Avalonia khi đóng gói MSIX lên Windows Store. **Bất kỳ thay đổi multi-target nào cũng tuyệt đối không được làm hỏng cơ chế này.**

---

## 2. Thiết kế Target Framework (TFM) và Runtime Identifiers (RID)

### 2.1 Bảng Phân bổ TFM và RID theo Project

| Project | Target Framework(s) | Runtime Identifiers (RIDs) | Ghi chú |
| :--- | :--- | :--- | :--- |
| `FShot.Core` | `net8.0` | Mở rộng thêm `linux-x64;linux-arm64` (và `osx-x64;osx-arm64` cho Phase 3) | Không đổi TFM. |
| `FShot.Rendering.Skia` | `net8.0` | Mở rộng thêm `linux-x64;linux-arm64` | Tự động kéo thêm `SkiaSharp.NativeAssets.Linux` khi build/publish cho Linux. |
| `FShot.Platform.Abstractions` | `net8.0` | Đa nền tảng | Project mới. |
| `FShot.Platform.Common` | `net8.0` | Đa nền tảng | Project mới. |
| `FShot.Platform.Win32` | `net8.0-windows10.0.19041.0` | `win-x64;win-arm64;win-x86` | Chỉ build khi TFM Windows được kích hoạt. |
| `FShot.Platform.Linux` | `net8.0` | `linux-x64;linux-arm64` | Build được trên mọi OS (dùng P/Invoke động `libX11` và managed `Tmds.DBus.Protocol`). |
| `FShot.UI` | Multi-target có điều kiện theo Host OS (xem mục 2.2) | `win-x64;win-arm64;win-x86;linux-x64;linux-arm64` | Đầu vào chung cho cả Windows Store lẫn Linux binary. |
| `FShot.UI.Tests` | Theo TFM của `FShot.UI` | Đa nền tảng | Chạy Headless Avalonia test trên cả Windows và Linux CI. |

### 2.2 Chiến lược Multi-Target Thông minh cho `FShot.UI.fsproj`

Để tránh lỗi trên máy phát triển Linux (không có Windows SDK / `.wapproj`) đồng thời giữ nguyên tương thích 100% với Visual Studio `.wapproj` trên máy Windows:

- **Trên máy Windows (`$([MSBuild]::IsOSPlatform('Windows')) == 'true'`):**
  - Mặc định `<TargetFrameworks>net8.0-windows10.0.19041.0;net8.0</TargetFrameworks>`.
  - Khi `FShot.Packaging.wapproj` gọi sang `FShot.UI.fsproj`, bổ sung thuộc tính điều phối `<SetTargetFramework>TargetFramework=net8.0-windows10.0.19041.0</SetTargetFramework>` trên ProjectReference trong `.wapproj` (hoặc giữ `net8.0-windows10.0.19041.0` đứng đầu danh sách `TargetFrameworks`), đảm bảo các target `FShotEnsureAvaloniaXamlCompilation` và `wappublish` hoạt động y hệt Phase 1.
- **Trên máy Linux (`$([MSBuild]::IsOSPlatform('Linux')) == 'true'`):**
  - Đặt `<TargetFramework>net8.0</TargetFramework>` (đơn target). Nhờ đó `dotnet build`, `dotnet run`, `dotnet test` trên Linux chạy thẳng không cần `EnableWindowsTargeting` và không tốn thời gian biên dịch `FShot.Platform.Win32`.

### 2.3 Điều kiện hóa Cấu hình Executable, Manifest và ProjectReference trong `FShot.UI.fsproj`

| Thuộc tính / Phụ thuộc | Khi `TargetFramework` là `net8.0-windows*` | Khi `TargetFramework` là `net8.0` (Linux) |
| :--- | :--- | :--- |
| `<OutputType>` | `WinExe` (ẩn cửa sổ console khi double-click trên Windows) | `Exe` (trên Linux không phân biệt PE GUI/CUI subsystem; `Exe` cho phép in trực tiếp `--help`, `--version`, `PrintGeometry` và binary PNG ra `stdout` mà không cần `AttachConsole`!) |
| `<ApplicationManifest>` | `app.manifest` (khai báo PerMonitorV2 DPI cho Win32) | Bỏ qua (không áp dụng cho ELF binary trên Linux) |
| `<AssemblyName>` | `FShot.UI` (giữ nguyên để không lệch `EntryPoint` trong `Package.appxmanifest` của MSIX!) | `fshot` (hoặc tạo symlink `fshot` khi đóng gói để người dùng gõ lệnh chuẩn UNIX chữ thường `fshot gui`) |
| `DefineConstants` | `WINDOWS` | `LINUX` |
| `ProjectReference` đặc thù | `FShot.Platform.Win32` | `FShot.Platform.Linux` |
| Native Skia Assets trên Linux | Không áp dụng | Bổ sung `SkiaSharp.NativeAssets.Linux` (hoặc `NoDependencies` tùy gói distro/Flatpak) cùng `HarfBuzzSharp.NativeAssets.Linux` để hiển thị chữ tiếng Việt/Nhật chính xác trên mọi distro. |

---

## 3. Tổ chức File Solution

Để lệnh `dotnet build` ở thư mục gốc trên Linux không vấp phải project `.wapproj` (vốn chỉ MSBuild trên Windows có Visual Studio Desktop Bridge SDK mới đọc được) và `FShot.Platform.Win32`:
- Giữ **`FShot.sln`** đầy đủ cho môi trường Windows / Visual Studio (thêm các project mới `Abstractions`, `Common`, `Linux`).
- Tạo thêm **`FShot.Linux.slnf`** (Solution Filter chuẩn của .NET CLI): lọc chỉ gồm `FShot.Core`, `FShot.Rendering.Skia`, `FShot.Platform.Abstractions`, `FShot.Platform.Common`, `FShot.Platform.Linux`, `FShot.UI` và toàn bộ 3+1 project `Tests`. Trên Linux, developer chỉ cần chạy `dotnet test FShot.Linux.slnf`.
