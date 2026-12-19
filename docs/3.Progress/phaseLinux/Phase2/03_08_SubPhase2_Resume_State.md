# RESUME STATE — F-Shot Linux (Phase 2) — Agent session snapshot

> File này ghi trạng thái chính xác để agent ở **session mới** tiếp tục ngay mà không cần đọc lại toàn bộ context.
> Ngày: 2026-12-19 (session sau 03_07 — **UI đã chạy & test được trên KDE Wayland**, 2 lỗi runtime đã sửa & verify).
> **ƯU TIÊN HIỆN TẠI:** UI chạy được (đã xong) → bước tiếp là **PL2.14** (hotkey Wayland + D-Bus service) đóng nốt Epic L7.

---

## 0. Tóm tắt trạng thái Sub-Phase 2 (PL2.01–PL2.14)

| Task | Nội dung | Trạng thái |
|:---|:---|:---|
| PL2.01–PL2.10 | Core (session, XDG paths, socket, startup, explorer, notify, clipboard) + X11 (screen, capture, hotkey, overlay) | ✅ build + test |
| PL2.11 | `DbusConnectionManager` + `PortalRequestExecutor` | ✅ build + 5 test |
| PL2.12 | `WaylandPortalCaptureService` + grim fallback + `WaylandScreenSliceMapper` | ✅ build + test (code đã có trong `src`) |
| PL2.13 | `WaylandMultiMonitorCoordinator` | ⚠️ **logic thuần xong (6 test)**, phần UI (mở N cửa sổ FullScreen per-monitor) chưa tích hợp |
| **PL2.14** | **`WaylandPortalHotkeyService` + D-Bus service `org.fshot.FShot`** | ❌ **chưa làm** (đây là việc còn lại duy nhất của Epic L7) |
| *(wire)* | `LinuxPlatformServicesFactory` thay `LinuxBootstrapStub` | ✅ X11 đầy đủ, Wayland tối thiểu (hotkey = `NoopHotkeys`), Headless = stub |

### Lỗi runtime đã phát hiện & sửa (verify trên máy KDE Wayland thật)
- **03_05** `Issue_WaylandScreenEnumerator_FS0039` — đã resolve (từ session trước).
- **03_06** `Issue_SaveDialog_Topmost_KDE_Wayland` — Save dialog bị chìm dưới overlay `Topmost=true` + không có re-entry guard (5 dialog chồng). **Đã sửa + verify** (`CaptureCanvas.axaml.fs`: guard `exportInProgress` + hạ `Topmost`/ẩn overlay quanh `SaveFilePickerAsync`).
- **03_07** `Issue_Clipboard_Copy_Image_KDE_Wayland` — copy fail âm thầm (thiếu `wl-copy` + UI bỏ qua `copyResult`). **Đã sửa + verify** (`LinuxClipboardService.fs` dùng Avalonia `IClipboard` ưu tiên, fallback `wl-copy`/`xclip`; `CaptureCanvas`/`App` kiểm tra `copyResult`).

---

## 1. Môi trường build (QUAN TRỌNG — dùng lại y nguyên)

- **SDK:** `~/.dotnet/dotnet` (SDK **8.0.428**, thỏa `global.json` 8.0.425). System `dotnet` là 10.0.116 → **KHÔNG dùng** (fail global.json).
- **Build:** `~/.dotnet/dotnet build FShot.Linux.slnf --no-restore -v m -m:1 -nodeReuse:false`
  - `-m:1` **bắt buộc** (restore/build song song bị race). `-nodeReuse:false` tránh MSBuild node cũ.
- **Restore** (nếu cần): `~/.dotnet/dotnet restore FShot.Linux.slnf` (cần mạng `nuget.org`).
- **Test Linux:** `~/.dotnet/dotnet test tests/FShot.Platform.Linux.Tests/FShot.Platform.Linux.Tests.fsproj --no-restore -m:1 -nodeReuse:false` → **52 passed** (tăng từ 47 do thêm test clipboard).
- Cảnh báo `NU1900` (mạng chặn data vulnerability) và `FS0988` (test main rỗng) là **pre-existing/benign**.

### Runtime (GUI testing) — dùng lại
- Phải chạy **`unsandboxed: true`** (sandbox chặn Wayland socket `/run/user/1000/wayland-0`, D-Bus session, mạng).
- Launch: `nohup ./src/FShot.UI/bin/Debug/net8.0/FShot.UI > /tmp/fshot_gui.log 2>&1 &`
- Stop: `pkill -f "FShot.UI"`
- **App log** ở `/home/lmo1720/.local/state/FShot/logs/FShot_Current.log` (KHÔNG phải stdout). Grep file này để verify.
- Môi trường: KDE Plasma Wayland (`XDG_SESSION_TYPE=wayland`, `DISPLAY=:1`), KDE Full session.

---

## 2. Kiến thức Avalonia 12.1.2 + Tmds.DBus đã chốt (reuse, đừng phá)

### Avalonia clipboard (dùng cho PL2.14 nếu cần clipboard)
- `DataObject`/`DataFormats` **deprecated** → dùng `DataTransfer` + `DataTransferItem` + `DataFormat` (namespace `Avalonia.Input`).
- `DataFormat.CreateBytesPlatformFormat("image/png")` (KHÔNG `CreateBytesApplicationFormat` — cái đó reject `image/png`).
- `DataTransferItem.Create(fmt, bytes)` / `.CreateText(text)`; `IClipboard.SetDataAsync(dt).GetAwaiter().GetResult()`.
- Lấy `IClipboard` qua `TopLevel.Clipboard` (`Window.Clipboard`); **không có** `Application.Current.Clipboard`.

### F# gotcha
- `async { try ... with ... finally ... }` **KHÔNG hỗ trợ** → reset flag thủ công ở cả nhánh success lẫn error.

### Tmds.DBus.Protocol 0.94.1 (dùng cho PL2.14)
1. `MessageValueReader<T> = (Message -> obj -> T)`; gọi `message.GetBodyReader()` → `Reader` (struct). `ReadUInt32` (KHÔNG `ReadUInt`), `ReadString`, `ReadDictionaryOfStringToVariantValue`, `ReadVariantValue`.
2. `MessageWriter`/`MessageBuffer` là **ref struct** → không `use`, không truyền hàm, không dùng trong `task {}`. Ghi inline qua DU (xem `PortalRequestExecutor`).
3. `WatchSignalAsync<T>(sender, path, iface, signal, reader, Action<Notification<T>>, ObserverFlags, bool, object)`.
4. **D-Bus service (PL2.14):** implement `IPathMethodHandler` (`Path`, `HandlesChildPaths`, `HandleMethodAsync(MethodContext)`); `MethodContext.Request/Connection/CreateReplyWriter(sig)/Reply/ReplyError/ReplyUnknownMethodError/Dispose`; đăng ký `connection.AddMethodHandler(handler)`; request name `connection.RequestNameAsync("org.fshot.FShot", RequestNameOptions.Default)` / `TryRequestNameAsync`.
5. `VariantValue.String/Bool/Byte/UInt` (static factory); `.GetString()` là method instance.
6. **Portal response code:** `0u` Ok, `1u`→`UserCancelled`, `2u`→`CaptureApiNotAvailable` (`PortalProtocol.mapResponseCode`).

---

## 3. Hợp đồng / type chính (reuse, đừng phá)

- `HotkeyAction` = `CaptureGui | CaptureFullScreen | CaptureScreenAtCursor` (`FShot.Core.Domain.Config`).
- `IGlobalHotkeyService.Start(bindings, onTriggered) -> HotkeyRegistrationStatus` (`Registered | PartiallyRegistered | DelegatedToDesktopPortal | UnsupportedByEnvironment`).
- `PlatformServices` / `PlatformCapabilities` (`Platform.fs`); `DisplayServerKind = Win32Desktop|X11|Wayland|Quartz|Headless`.
- `CaptureResult` (`Pixels/Width/Height/Stride/PixelFormat/VirtualBounds/ScaleFactor/ScreenIndex`); `LogicalSelectionToPhysical` xử lý crop.
- `ScreenInfo` (`Index/Name/IsPrimary/VirtualBounds/ScaleFactor`).
- **`PlatformRuntime`** (trong `FShot.UI`) là bridge forward-reference; `App.Platform` ủy quyền sang nó. Đừng bypass.
- `LinuxPlatformServicesFactory.create(notifications)` — nhánh Wayland hiện gắn `NoopHotkeys` (cần thay bằng `WaylandPortalHotkeyService` ở PL2.14).

---

## 4. Quyết định kỹ thuật (đừng phá)

1. `PlatformRuntime` là bridge forward-reference.
2. `$APPIMAGE` đọc eager trong constructor `LinuxStartupService`.
3. `-m:1` bắt buộc cho restore/build.
4. MSBuild condition dùng `$([MSBuild]::IsOSPlatform('Linux'))` (không nháy lồng — MSB4092).
5. `MessageWriter`/`MessageBuffer` ref struct → ghi inline qua DU.
6. SkiaSharp `SKBitmap.Decode` + `Copy(SKColorType.Bgra8888)` để chuẩn hóa PNG → Bgra32.
7. **Thứ tự Compile `FShot.Platform.Linux.fsproj` top-down:** append file mới sau `WaylandMultiMonitorCoordinator.fs`, trước/around `LinuxBootstrapStub.fs`; factory đặt sau cùng. `WaylandScreenEnumerator.fs` hiện đặt sau `WaylandMultiMonitorCoordinator.fs`.

---

## 5. Việc cần làm tiếp (theo ưu tiên)

1. **PL2.14 (ƯU TIÊN CAO NHẤT):**
   - `WaylandPortalHotkeyService`: gọi `org.freedesktop.portal.GlobalShortcuts` (`CreateSession` → `BindShortcuts` cho `capture-gui`/`capture-fullscreen`/`capture-cursor-screen`), lắng nghe signal `Activated`.
   - Adapter D-Bus `org.fshot.FShot` với method `GuiCapture()`/`FullScreenCapture()`/`OpenConfig()`/`OpenLauncher()` (gọi qua `fshot gui` lẫn `dbus-send`/`gdbus`).
   - Wire vào `LinuxPlatformServicesFactory` (thay `NoopHotkeys`), kết nối `LinuxPlatformServices.create()`.
   - Verify trên KDE Wayland: hotkey toàn cục + CLI trigger.
2. **PL2.13 (phần UI):** mở N cửa sổ `CaptureOverlayWindow` FullScreen per-monitor (tích hợp `WaylandMultiMonitorCoordinator` vào `FShot.UI`).
3. Cập nhật checklist `03_20_SubPhase2_...md` + `03_00_Linux_Progress_Overview.md` cho khớp tiến độ (PL2.12/PL2.13 đánh dấu xong, PL2.14 còn lại).

> **Giới hạn:** D-Bus/X11/Wayland chỉ **compile-verified** với các phần chưa verify runtime; UI đã verify trên KDE Wayland cho luồng Save/Copy. Hotkey Wayland hiện `NoopHotkeys` (chưa hoạt động) cho tới khi PL2.14 xong.
