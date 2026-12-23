# RESUME STATE — F-Shot Linux (Phase 2) — Agent session snapshot

> File này ghi trạng thái chính xác để agent ở **session mới** tiếp tục được ngay mà không cần đọc lại toàn bộ context.
> Ngày: 2026-12-19.

---

## 0. Mục tiêu tổng thể

Đang port F-Shot (app chụp màn hình, F#/Avalonia/SkiaSharp) sang Linux theo quy trình
`docs/3.Progress/phaseLinux/03_00_Linux_Progress_Overview.md`.

- **Sub-Phase 1 (PL1.01–PL1.09): HOÀN THÀNH 100%.**
- **Sub-Phase 2 (PL2.01–PL2.14): đang làm dở** — đã xong PL2.01–PL2.10, đang viết PL2.11 (lỗi build cần sửa), chưa làm PL2.12–PL2.14 + **wire factory**.

---

## 1. Môi trường build (QUAN TRỌNG — dùng lại y nguyên)

- **SDK:** `/home/lmo1720/.dotnet/dotnet` (cài **SDK 8.0.428** thỏa `global.json` 8.0.425 qua `latestPatch`).
- **Restore:** cần mạng `nuget.org`. Hiện **thread đang chạy `unsandboxed`** (mạng có sẵn, không cần `allow_hosts`).
- **Build:** bắt buộc **`-m:1`** (nối tiếp) — vì restore song song bị race (`_GenerateRestoreProjectPathWalk` fail lặng lẽ). Ví dụ:
  ```
  /home/lmo1720/.dotnet/dotnet build src/FShot.Platform.Linux/FShot.Platform.Linux.fsproj -c Debug --nologo --no-restore -m:1
  /home/lmo1720/.dotnet/dotnet test FShot.Linux.slnf -c Debug --nologo -m:1
  ```
- **Test Unix socket** (`UnixSocketSingleInstanceTests`) cần `unsandboxed: true` (sandbox chặn syscall `socket(AF_UNIX)` → "Permission denied").
- **Đã tạo** `DisableWorkloadResolver.sentinel` trong `~/.dotnet/sdk/8.0.428/` (fix lỗi MSB4276).
- **FShot.Linux.slnf** đã tồn tại (loại trừ Win32 + wapproj).

### Kết quả test hiện tại: **480 tests xanh (0 fail)**
`FShot.Core.Tests` 263 · `FShot.Rendering.Skia.Tests` 22 · `FShot.UI.Tests` 163 · `FShot.Platform.Linux.Tests` 32.

---

## 2. Kiến trúc đã thiết lập (Sub-Phase 1 + nền Sub-Phase 2)

- Các project: `FShot.Core`, `FShot.Platform.Abstractions` (hợp đồng), `FShot.Platform.Common` (dùng chung), `FShot.Platform.Win32` (adapter), `FShot.Platform.Linux` (đang viết backend thật), `FShot.UI` (multi-target net8.0 Linux / net8.0-windows Win).
- **`PlatformRuntime`** (trong `FShot.UI`) là bridge tránh forward-reference (các Window biên dịch trước `App` dùng `PlatformRuntime.current().*`; `App.Platform` ủy quyền sang nó).
- **`FShot.UI.fsproj`** multi-target bằng `Condition="$([MSBuild]::IsOSPlatform('Linux'))"` (không dùng dấu nháy lồng nhau — từng lỗi MSB4092).
- `Program.fs` gọi `#if WINDOWS → Win32PlatformServices.create` / `#else → LinuxBootstrapStub.create` (ĐÂY LÀ CHỖ CHƯA WIRE — xem mục 6).

---

## 3. Trạng thái Sub-Phase 2 (chi tiết từng task)

| Task | Nội dung | Trạng thái |
|:---|:---|:---|
| PL2.01 | `LinuxSessionDetector` (chống bẫy XWayland) + `LinuxPackageInfo` | ✅ build + 15 test |
| PL2.02 | `LinuxPlatformPaths` (XDG + `user-dirs.dirs` + geteuid 0700) | ✅ + 9 test |
| PL2.03 | `UnixSocketSingleInstanceService` (stale socket recovery) | ✅ + 3 test (unsandboxed) |
| PL2.04 | `LinuxStartupService` (.desktop + `$APPIMAGE` eager) | ✅ + 5 test |
| PL2.05 | `LinuxFileExplorerService` (xdg-open + D-Bus FileManager1) | ✅ build |
| PL2.06 | `LinuxNotificationService` (D-Bus Notify + fallback) | ✅ build |
| PL2.07 | `LinuxClipboardService` (wl-copy/xclip) | ✅ build |
| PL2.08 | `X11ScreenEnumerator` (libXrandr XRRGetMonitors) | ✅ build |
| PL2.09 | `X11CaptureService` (XGetImage + chuẩn hóa Alpha) | ✅ build |
| PL2.10 | `X11GlobalHotkeyService` (XGrabKey 4 lock variants) + `X11OverlayPositioner` (EWMH) | ✅ build |
| **PL2.11** | **`DbusConnectionManager` (done) + `PortalRequestExecutor` (5 lỗi build)** | ⚠️ **ĐANG SỬA** |
| PL2.12 | `WaylandPortalCaptureService` + `WaylandScreenSliceMapper` | ❌ chưa làm |
| PL2.13 | `WaylandMultiMonitorCoordinator` | ❌ chưa làm |
| PL2.14 | `WaylandPortalHotkeyService` + D-Bus service `org.fshot.FShot` | ❌ chưa làm |
| *(wire)* | `LinuxPlatformServicesFactory` thay `LinuxBootstrapStub` | ❌ chưa làm |

### Files đã tạo trong `src/FShot.Platform.Linux/`
```
Environment/LinuxSessionDetector.fs
Environment/LinuxPackageInfo.fs
Paths/LinuxPlatformPaths.fs
Lifecycle/UnixSocketSingleInstance.fs
Startup/LinuxStartupService.fs
FileSystem/LinuxFileExplorerService.fs
Notifications/LinuxNotificationService.fs
Clipboard/LinuxClipboardService.fs
X11/X11ScreenEnumerator.fs
X11/X11CaptureService.fs
X11/X11GlobalHotkeyService.fs
X11/X11OverlayPositioner.fs
Dbus/DbusConnectionManager.fs        (build OK)
Dbus/PortalRequestExecutor.fs        (5 lỗi build — xem mục 4)
LinuxBootstrapStub.fs                (vẫn còn, sẽ thay bằng factory)
```
Thứ tự Compile trong `FShot.Platform.Linux.fsproj` đang là đúng thứ tự trên.

### Files test trong `tests/FShot.Platform.Linux.Tests/`
`SessionDetectorTests.fs` (15) · `LinuxPlatformPathsTests.fs` (9) · `UnixSocketSingleInstanceTests.fs` (3) · `LinuxStartupTests.fs` (5).

---

## 4. LỖI BUILD HIỆN TẠI (PL2.11 PortalRequestExecutor) + CÁCH SỬA

File `src/FShot.Platform.Linux/Dbus/PortalRequestExecutor.fs` đang có **5 lỗi build**. Đã reverse-engineer được API đúng của **Tmds.DBus.Protocol 0.94.1**:

1. **`MessageValueReader<T>` là delegate `T -> Message`** (tham số là `Message`, KHÔNG phải `Reader`). Phải gọi `message.GetBodyReader()` để lấy `Reader` (struct có `ReadUInt`, `ReadString`, `ReadDictionaryOfStringToVariantValue`, ...).
   ```fsharp
   let reader = MessageValueReader<PortalResponse>(fun message ->
       let r = message.GetBodyReader()
       let code = r.ReadUInt()
       let results = r.ReadDictionaryOfStringToVariantValue()
       { Code = code; Results = results })
   ```
2. **`WatchSignalAsync<T>` generic overload** cần thêm các tham số: `ObserverFlags`, `bool`, `obj`:
   ```
   WatchSignalAsync<T>(sender, path, iface, signal, MessageValueReader<T>, Action<Notification<T>>, ObserverFlags, bool, object)
   ```
   Gọi thử: `connection.WatchSignalAsync(dest, path, iface, "Response", reader, handler, ObserverFlags.None, false, null)`.
   - `Notification<T>` có `.Value` / `.HasValue` / `.Exception`.
   - `ObserverFlags` là enum (dùng `ObserverFlags.None`).

### Các API Tmds.DBus.Protocol 0.94.1 khác (đã xác nhận, dùng cho PL2.12–PL2.14)
- `new DBusConnection(DBusAddress.Session)`; `ConnectAsync()`; `Dispose()`.
- `connection.GetMessageWriter()` → `MessageWriter` (**ref struct, không `use` được**).
- `writer.WriteMethodCallHeader(dest, path, iface, member, signature, MessageFlags.None)`.
- `writer.WriteString / WriteUInt32 / WriteInt32 / WriteArray(string[]) / WriteDictionary(KeyValuePair<string,VariantValue>[])`.
- `VariantValue.Byte / .String / .UInt / .Bool / ...` (factory).
- `writer.CreateMessage()` → `MessageBuffer`; `connection.CallMethodAsync(MessageBuffer)`.
- `connection.UniqueName` (property, ví dụ `":1.142"`).
- `connection.RequestNameAsync(name, RequestNameOptions)` (cho PL2.14 D-Bus service).
- **Lưu ý:** `MessageWriter`/`MessageBuffer` là ref struct → **không dùng trong `task { }`**; dùng code đồng bộ `.GetAwaiter().GetResult()`.

### Vì sao dùng 0.94.1 (không phải 0.21.2 như thiết kế)
0.21.2 có vulnerability **GHSA-xrw6-gwf8-vvr9** + không có XML docs. 0.94.1 đổi tên `Connection`→`DBusConnection`, `Address`→`DBusAddress`, có XML docs.

---

## 5. Thiết kế còn lại (đã đọc đầy đủ)

- **PL2.12** (`docs/.../06_02_WaylandCaptureAndScreenMapping.md`): `org.freedesktop.portal.Screenshot` (options `handle_token`, `interactive=false`); đọc `uri` từ results → giải mã PNG (SkiaSharp) → xóa file tạm; fallback `grim -t ppm -` cho wlroots. `WaylandScreenSliceMapper` map mixed-DPI bằng `ratioX/imgW...`.
- **PL2.13** (`06_03`): `WaylandMultiMonitorCoordinator` — N cửa sổ `FullScreen` per-monitor, đồng bộ freeze-frame.
- **PL2.14** (`06_03`): `org.freedesktop.portal.GlobalShortcuts` (CreateSession/BindShortcuts, signal `Activated`) + D-Bus service `org.fshot.FShot` (`RequestNameAsync`) + CLI trigger (Unix socket).
- **Portal response code**: `0u` Ok, `1u` → `CaptureError.UserCancelled`, `2u` → `CaptureApiNotAvailable`.

---

## 6. VIỆC CUỐI CÙNG: wire factory (bắt buộc để app dùng backend thật)

Hiện `Program.fs` (`#else` Linux) gọi `LinuxBootstrapStub.create` (ảnh giả). Cần tạo **`LinuxPlatformServicesFactory`** (thiết kế `04_01`) thay thế:
- `LinuxSessionDetector.detect()` → nếu X11 thì dùng `X11ScreenEnumerator` + `X11CaptureService` + `X11GlobalHotkeyService` + `X11OverlayPositioner`; nếu Wayland thì dùng các service Wayland (PL2.12–2.14).
- Dùng `LinuxPlatformPaths`, `LinuxPackageInfo`, `UnixSocketSingleInstanceService`, `LinuxStartupService`, `LinuxFileExplorerService`, `LinuxNotificationService(fallback Avalonia)`, `LinuxClipboardService`.
- Sửa `Program.fs` `#else` → `LinuxPlatformServicesFactory.create(new AvaloniaNotificationService())`.

---

## 7. Quyết định kỹ thuật quan trọng (đừng phá)

1. **`PlatformRuntime`** là bridge forward-reference (Window biên dịch trước `App`).
2. **`$APPIMAGE` đọc eager** trong constructor `LinuxStartupService` (mất giá trị khi đọc từ async thread pool).
3. **`-m:1`** bắt buộc cho restore/build (race).
4. **MSBuild condition** dùng `$([MSBuild]::IsOSPlatform('Linux'))` (bool, không nháy lồng).
5. `CaptureError.UserCancelled` đã có trong `FShot.Core.Domain.Capture.fs`.

---

## 8. Việc cần làm tiếp (thứ tự đề xuất)

1. Sửa 5 lỗi build `PortalRequestExecutor.fs` (mục 4) → build xanh.
2. PL2.12: `WaylandPortalCaptureService` + `WaylandScreenSliceMapper`.
3. PL2.13: `WaylandMultiMonitorCoordinator` (có thể để scaffold đơn giản).
4. PL2.14: `WaylandPortalHotkeyService` + D-Bus service.
5. **Wire `LinuxPlatformServicesFactory`** + sửa `Program.fs`.
6. Chạy `dotnet test FShot.Linux.slnf -m:1` xác nhận 480+ tests xanh.
7. Cập nhật `03_20_SubPhase2_...md` + `03_00_...md` đánh dấu task hoàn thành + viết báo cáo `Phase2/`.

> **Giới hạn:** toàn bộ D-Bus/X11/Wayland chỉ **compile-verified**, chưa runtime-verify (sandbox headless, không X server / session D-Bus / compositor). Verify thật cần máy Linux desktop.
