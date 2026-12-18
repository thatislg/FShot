# Báo cáo tiến độ — Sub-Phase 1: Cross-Platform Abstraction, Common Layer & Multi-Target UI

---

## Ngày

2026-12-19

## Task / Epic

Toàn bộ **Sub-Phase 1** (9/9 tasks): `PL1.01` → `PL1.09` (Epic L1, L2, L3) — Milestones `P2.M01` & `P2.M02`.

## Tài liệu thiết kế đối chiếu

- [01_Platform_Abstractions](file:///home/lmo1720/LMO-LAB/FShot/docs/2.Design/Phase2/01_Platform_Abstractions) (`01_01`..`01_04`)
- [02_Platform_Common](file:///home/lmo1720/LMO-LAB/FShot/docs/2.Design/Phase2/02_Platform_Common) (`02_01`..`02_03`)
- [03_Build_And_UI_Adaptation](file:///home/lmo1720/LMO-LAB/FShot/docs/2.Design/Phase2/03_Build_And_UI_Adaptation) (`03_01`, `03_02`)

## Nội dung đã làm

### Epic L1 — `FShot.Platform.Abstractions` (PL1.01–PL1.03)
- Thêm case `CaptureError.UserCancelled` (phục vụ luồng hủy trên Wayland Portal).
- Project mới `FShot.Platform.Abstractions` (`net8.0`, chỉ phụ thuộc `FShot.Core`): `ScreenInfo`, `IScreenEnumerator`, `IClipboardService`/`ClipboardError`, mô hình phím trung lập (`KeyModifiers`/`LogicalHotkeyKey`/`ParsedHotkey`/`HotkeyBinding`/`HotkeyRegistrationStatus`/`IGlobalHotkeyService`), `ISingleInstanceService`, `IPlatformPaths`/`IPackageInfo`, `IStartupService`, `INotificationService`, `IFileExplorerService`, `PlatformCapabilities`/`IOverlayWindowPositioner`/`PlatformServices`.

### Epic L2 — `FShot.Platform.Common` + Adapter Win32 (PL1.04–PL1.06)
- `ConfigStore`/`FlameshotIniParser`/`FlameshotConfigMigrator` chuyển sang `Common`: tham số hóa `IPlatformPaths` (`initialize`), `defaultConfigDir()/defaultConfigFile()` thành hàm, `watchConfig` lắng nghe cả `Changed`/`Created`/`Renamed` (bắt đúng `IN_MOVED_TO` của inotify), fallback `savePath` chéo OS qua `GetFlameshotIniCandidates()`.
- `HotkeyParser` trung lập (`parse`/`format(hotkey, osKind)`/`isDangerous(hotkey, osKind)` — chặn `Ctrl+Alt+F1..F12` trên Linux), `StubCaptureService`+`BitmapAdapter` (tiêm `IScreenEnumerator`), `TrayIcon` (tiêm `IScreenEnumerator`, bọc lỗi SNI).
- 10 adapter `Win32*` + factory `Win32PlatformServices.create(notifications)`: `Win32PlatformPaths`, `Win32PackageInfo`, `Win32ScreenEnumerator`, `Win32ClipboardService`, `Win32GlobalHotkeyService` (ánh xạ `LogicalHotkeyKey → VK_*`), `Win32SingleInstanceService`, `Win32StartupService`, `Win32FileExplorerService`, `Win32OverlayPositioner`.
- Hợp nhất `ScreenInfo` về `Abstractions`; `SingleInstance.fs` dùng `IpcMessage` (Abstractions, kèm `WorkingDirectory`).

### Epic L3 — Multi-Targeting & UI Decoupling (PL1.07–PL1.09)
- **Multi-target `FShot.UI.fsproj`**: `net8.0` (Linux, `Exe`, `LINUX`, ref `FShot.Platform.Linux`) vs `net8.0-windows10.0.19041.0` (Windows, `WinExe`, `WINDOWS`, ref `FShot.Platform.Win32`), native assets `SkiaSharp/HarfBuzzSharp.NativeAssets.Linux`.
- **`FShotLog`**: `initialize(logDir)`, fallback an toàn XDG/temp, no-op khi filesystem read-only (AppImage/Flatpak).
- **`FShot.Platform.Linux`** + `LinuxBootstrapStub` (XDG paths cơ bản, `StubCaptureService`, no-op clipboard/hotkeys/startup/file-explorer).
- **`FShot.Linux.slnf`** (loại trừ Win32 + wapproj) + cập nhật `FShot.sln`.
- **Composition Root** (`Program.fs`) bọc `#if WINDOWS`; module cầu nối **`PlatformRuntime`** (giải forward-reference khi Window biên dịch trước `App`).
- **Gỡ toàn bộ phụ thuộc Win32 khỏi 11 file UI**: `App.axaml.fs`, `Program.fs`, `CaptureCanvas`, `CaptureOverlayWindow` (gỡ P/Invoke `user32.dll` + reflection `HWND`), `NotificationWindow`, `PinWindow`, `LauncherWindow`, `SettingsWindow`, `AboutWindow` — tất cả qua `PlatformRuntime.current().*`.
- **UX đa nền tảng**: trung lập hóa chuỗi "Windows" (startup/tagline/openDir) trong vi/en/ja; nhãn phím `Super`/`Win`/`Cmd` theo `OsKind`; `AboutWindow` hiển thị `Phiên bản x.y.z • Linux (Wayland/X11)`; font fallback CJK qua `SKFontManager.MatchCharacter`.
- **Multi-target `FShot.UI.Tests`** (gating 4 test đặc thù Win32), `FakePlatformServices` cho headless test.

## Vấn đề gặp phải & Cách giải quyết

1. **Môi trường SDK**: `global.json` khóa `8.0.425` nhưng máy chỉ có SDK `10.0.116`. → Cài `.NET SDK 8.0.428` vào `~/.dotnet` (thỏa `latestPatch`).
2. **Restore offline**: cache NuGet thiếu đúng phiên bản (Avalonia 12.1.2, SkiaSharp 4.152.0, Vortice…). → Restore từ `nuget.org` (cấp quyền network + ghi `~/.nuget`).
3. **Lỗi `MSB4276` (workload resolver)** do `~/.dotnet/sdk-manifests/8.0.100` cũ. → Tạo `DisableWorkloadResolver.sentinel` trong SDK.
4. **Restore song song fail lặng lẽ** (`_GenerateRestoreProjectPathWalk`). → Dùng `-m:1` (restore/build nối tiếp).
5. **Forward-reference F#**: các Window biên dịch trước `App` nên không truy cập được `App.Platform`. → Module `PlatformRuntime` (biên dịch sớm, giống pattern `ConfigRuntime`).
6. **`libSkiaSharp.so` không load** trên Linux. → Thêm `SkiaSharp.NativeAssets.Linux` cho `FShot.Rendering.Skia`/`FShot.UI`.
7. **3 test portability** (đường dẫn Windows + nội dung đã localize). → Sửa test dùng `Path.Combine` / `Localizer.get`.

## Build / Test / Runtime Verify

- `dotnet build FShot.Linux.slnf` (`-m:1`): ✅ 0 error.
- `dotnet test FShot.Linux.slnf` (`-m:1`): ✅ **448 tests pass** — `FShot.Core.Tests` 263, `FShot.Rendering.Skia.Tests` 22, `FShot.UI.Tests` 163.
- Build Windows (net8.0-windows, `-p:EnableWindowsTargeting=true`): ✅ 0 error (adapter + gỡ module không gây hồi quy biên dịch).
- Runtime GUI thật: ⚠️ chưa verify (sandbox headless, không có X11/Wayland).

## Tiếp theo

**Sub-Phase 2 (PL2.01–PL2.14)** — Linux Core, X11 & Wayland Backends: `LinuxSessionDetector`, XDG paths (`user-dirs.dirs`), Unix Socket IPC, clipboard/notification D-Bus, `XShm`/`XRandR`/`XGrabKey`, D-Bus Portal capture/hotkey.
