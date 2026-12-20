# RESUME STATE — F-Shot Linux (Phase 2) — Agent session snapshot

> File này ghi trạng thái chính xác để agent ở **session mới** tiếp tục ngay mà không cần đọc lại toàn bộ context.
> Ngày: 2026-12-20 (session sau 03_08 — **PL2.14 đã hoàn thành code + build + test + verify runtime; đã commit `26b46f9`**).
> **ƯU TIÊN HIỆN TẠI:** Sub-Phase 2 code+runtime DONE (14/14). Còn lại: (a) bấm phím Print thủ công để xác nhận signal `Activated` — đang **bị Flameshot (flatpak) chiếm Print**, (b) phần UI `WaylandMultiMonitorCoordinator` (tạm hoãn). Sub-Phase 3 (`03_30`) vẫn PENDING.

---

## 0. Tóm tắt trạng thái Sub-Phase 2 (PL2.01–PL2.14)

| Task | Nội dung | Trạng thái |
|:---|:---|:---|
| PL2.01–PL2.10 | Core + X11 (screen, capture, hotkey, overlay) | ✅ build + test |
| PL2.11 | `DbusConnectionManager` + `PortalRequestExecutor` | ✅ build + 5 test |
| PL2.12 | `WaylandPortalCaptureService` + grim + `WaylandScreenSliceMapper` | ✅ build + test |
| PL2.13 | `WaylandMultiMonitorCoordinator` | ⚠️ logic thuần xong (6 test), phần UI chưa tích hợp |
| **PL2.14** | **`WaylandPortalHotkeyService` + D-Bus service `org.fshot.FShot`** | ✅ **code + build + 9 test mới + verify runtime** |
| *(wire)* | `LinuxPlatformServicesFactory` | ✅ X11 đầy đủ, Wayland đầy đủ (thay `NoopHotkeys`), Headless stub |

---

## 1. Việc đã hoàn thành trong session này (PL2.14)

### Files mới
1. **`src/FShot.Platform.Linux/Wayland/WaylandPortalHotkeyService.fs`**
   - Module `WaylandPortalHotkeyProtocol` (thuần, test được): `shortcutIdOfAction`, `shortcutIdToAction`, `descriptionOfAction`, `preferredTriggerOf` (dùng `HotkeyParser.format` với `OsKind.Linux`), `buildShortcutDescriptors`.
   - `WaylandPortalHotkeyService()` implement `IGlobalHotkeyService`:
     - `Start`: `DbusConnectionManager.getConnection()` → `CreateSession` (đọc reply `o` qua `ReadObjectPathAsString`) → `BindShortcuts` (signature `oa{sv}sa{sv}`, viết dict `shortcut_id → {description, preferred_trigger}` bằng `Dict<string, VariantValue>` + `AsVariantValue()`), rồi `WatchSignalAsync` signal `Activated` trên object path của session.
     - Signal `Activated`: đọc `(o handle, s shortcut_id, t timestamp)` → `shortcutIdToAction` → dispatch `onTriggered` qua `Dispatcher.UIThread.InvokeAsync` (marshal sang UI thread).
     - Trả về `DelegatedToDesktopPortal` khi thành công; `UnsupportedByEnvironment` khi thiếu D-Bus/portal/BindShortcuts fail.
     - `UpdateBindings` re-bind; `Stop`/`Dispose` dispose watcher (KHÔNG dispose connection — singleton thuộc `DbusConnectionManager`).

2. **`src/FShot.Platform.Linux/Dbus/FShotDbusService.fs`**
   - Module `FShotDbusProtocol` (thuần): `busName = "org.fshot.FShot"`, `objectPath = "/org/fshot/FShot"`, DU `Command` (`GuiCapture|FullScreenCapture|OpenConfig|OpenLauncher`), `commandName`, `methodToCommand`, `commandToHotkeyAction`.
   - `FShotDbusService(dispatch)` implement `IPathMethodHandler` (`Path`, `HandlesChildPaths=false`, `HandleMethodAsync`). `Start(conn)` gọi `AddMethodHandler` + `TryRequestNameAsync`; `Stop(conn)` gọi `RemoveMethodHandler` + `ReleaseNameAsync`.

### Files sửa
3. **`src/FShot.Platform.Linux/LinuxPlatformServicesFactory.fs`**
   - Xóa `NoopHotkeys` (type private cũ). Thêm `setCommandHandler` / `dispatchCommand` (hook cầu nối lệnh D-Bus → UI, mặc định no-op an toàn; marshal qua `Dispatcher.UIThread`).
   - Nhánh Wayland: `Hotkeys = new WaylandPortalHotkeyService()`; khởi tạo `FShotDbusService(dispatchCommand).Start(conn)` best-effort (không crash khi thiếu bus).

4. **`src/FShot.Platform.Linux/FShot.Platform.Linux.fsproj`**: thêm `Dbus\FShotDbusService.fs` sau `PortalRequestExecutor.fs`; thêm `Wayland\WaylandPortalHotkeyService.fs` sau `WaylandScreenEnumerator.fs` (trước `LinuxBootstrapStub.fs`).

### Tests mới (9 test — tổng 61 passed)
5. **`tests/FShot.Platform.Linux.Tests/WaylandPortalHotkeyServiceTests.fs`** (5 test): mapping shortcut id ↔ action, format `preferred_trigger`, `buildShortcutDescriptors`.
6. **`tests/FShot.Platform.Linux.Tests/FShotDbusServiceTests.fs`** (4 test): `commandName`, `methodToCommand`, `commandToHotkeyAction`, `busName`/`objectPath`.
7. **`tests/FShot.Platform.Linux.Tests/FShot.Platform.Linux.Tests.fsproj`**: thêm 2 file test trước `Program.fs`.

---

## 2. Kết quả build & test (đã chạy)

- **Build:** `~/.dotnet/dotnet build FShot.Linux.slnf --no-restore -v m -m:1 -nodeReuse:false` → **Build succeeded, 0 error** (warning `NU1900`/`FS0988` pre-existing/benign).
- **Test:** `~/.dotnet/dotnet test tests/FShot.Platform.Linux.Tests/... --no-restore -m:1 -nodeReuse:false` → **61 passed** (52 baseline + 9 mới).
  - ⚠️ Trong sandbox, 2 test `UnixSocketSingleInstanceTests` fail `Permission denied` (seccomp chặn `AddressFamily.Unix` socket). Chạy `unsandboxed: true` → **61 passed, 0 failed**. Đây là hạn chế môi trường sandbox, KHÔNG phải lỗi code.

---

## 3. Việc còn lại (ưu tiên tiếp theo)

1. ✅ **Verify runtime trên KDE Wayland (đã xong, 23:32):**
   - Root cause hang: handshake portal chạy **synchronously trên Avalonia UI thread** (`WatchSignalAsync`/`CallMethodAsync` qua `GetAwaiter().GetResult()`) bắt `SynchronizationContext` → deadlock async-over-sync (không có log `[Hotkey]`). **Fix:** bọc `startInternal` trong `Task.Run(...)` (threadpool, không có `SynchronizationContext`) — xem `WaylandPortalHotkeyService.fs`.
   - Log `[Hotkey] Global hotkey delegated to desktop portal` xuất hiện; FShot session đăng ký trên portal (`/org/freedesktop/portal/desktop/session/1_424/fshot_session_…`).
   - `org.fshot.FShot` có trên session bus; `gdbus … org.fshot.FShot.GuiCapture` trả `()` và overlay mở.

2. ⚠️ **Chưa bấm phím Print thủ công** — bị **Flameshot (flatpak 15.0.0) chiếm giữ**. Chi tiết:
   - `~/.config/kglobalshortcutsrc` ghi `[org.flameshot.Flameshot.desktop] Capture=Print` → KDE chưa thể tự gán Print cho FShot.
   - Khi FShot chạy `BindShortcuts` với `preferred_trigger=Print`, KDE mở **System Settings → Shortcuts** (`systemsettings kcm_keys`) để xin người dùng cấp phép (cơ chế bình thường của `GlobalShortcuts` portal trên Wayland — KHÔNG phải lỗi code).
   - **Cách xử lý:** trong cửa sổ Shortcuts đó, xóa/bỏ Print khỏi Flameshot và gán cho F-Shot (hoặc `flatpak uninstall org.flameshot.Flameshot` nếu không dùng).
   - ⚠️ **Quan trọng (chưa xong, thuộc Sub-Phase 3):** FShot đang chạy dạng binary thô, **chưa có file `.desktop` / app_id** (`PL3.01`/`PL3.02` PENDING). KDE GlobalShortcuts nhận diện app qua app_id `org.fshot.FShot` + file `.desktop` trùng khớp — thiếu chúng thì binding Print → FShot **không lưu bền** qua lần đăng nhập. Cần hoàn thành `.desktop`/AppStream ở Sub-Phase 3.

3. ~~Wire D-Bus → App handler~~ **ĐÃ XONG**: `App.HandleDbusCommand` (instance + static) ánh xạ tên method → overlay/capture/settings/launcher; `Program.fs` gọi `LinuxPlatformServicesFactory.setCommandHandler`. Build ✅ 0 error, test ✅ 61/61.
4. **PL2.13 phần UI (tạm hoãn):** mở N cửa sổ `CaptureOverlayWindow` FullScreen per-monitor (tích hợp `WaylandMultiMonitorCoordinator` vào `FShot.UI`).
5. ✅ Cập nhật checklist (item runtime PL2.14 trong `03_20_...md` đã đánh dấu).

> **Commit:** `26b46f9` đã commit 13 file (PL2.14). Resume này + phát hiện xung đột Print sẽ commit riêng.

---

## 4. Môi trường build (dùng lại y nguyên — đừng phá)

- **SDK:** `~/.dotnet/dotnet` (8.0.428). System `dotnet` 10.0.116 **KHÔNG dùng**.
- **Build:** `~/.dotnet/dotnet build FShot.Linux.slnf --no-restore -v m -m:1 -nodeReuse:false` (`-m:1`/`-nodeReuse:false` bắt buộc).
- **Test Linux:** `~/.dotnet/dotnet test tests/FShot.Platform.Linux.Tests/FShot.Platform.Linux.Tests.fsproj --no-restore -m:1 -nodeReuse:false` → **61 passed** (cần `unsandboxed: true` để 2 test Unix socket không fail `Permission denied`).
- Runtime GUI: `unsandboxed: true`; launch `nohup ./src/FShot.UI/bin/Debug/net8.0/FShot.UI > /tmp/fshot_gui.log 2>&1 &`; stop `pkill -f "FShot.UI"`; log ở `/home/lmo1720/.local/state/FShot/logs/FShot_Current.log`.

---

## 5. Kiến thức Tmds.DBus.Protocol 0.94.1 đã chốt (reuse, đừng đoán)

- `DBusConnection.TryRequestNameAsync(string, RequestNameOptions) -> Task<bool>`; `ReleaseNameAsync(string) -> Task<bool>` (bỏ giá trị trả về bằng `|> ignore`); `AddMethodHandler(IPathMethodHandler)` / `RemoveMethodHandler(string)` trả `void`.
- `DBusConnection.CallMethodAsync<T>(MessageBuffer, MessageValueReader<T>, object state) -> Task<T>` (đọc reply có body).
- `WatchSignalAsync<T>(sender, path, iface, signal, MessageValueReader<T>, Action<Notification<T>>, ObserverFlags, bool, object) -> ValueTask<IDisposable>` (overload **không** có SynchronizationContext).
- `MessageWriter`/`MessageBuffer` là **ref struct** → ghi inline, không `use`, không truyền hàm.
- `MessageWriter` có `WriteObjectPath(String)`, `WriteDictionary(Dictionary<string, VariantValue>)`, `WriteMethodCallHeader(dest, path, iface, member, sig, flags)`, `CreateMessage()`.
- `Reader`: `ReadObjectPathAsString()`, `ReadString()`, `ReadUInt64()`, `ReadUInt32()`.
- `Dict<'K,'V>` có `.Add(key, value)` và `.AsVariantValue()` (implicit `op_Implicit` → `VariantValue`).
- `IPathMethodHandler` = `Path` + `HandlesChildPaths` + `HandleMethodAsync(MethodContext) -> ValueTask`; `MethodContext.Request` (`Message`), `.CreateReplyWriter(sig)`, `.Reply(MessageBuffer)`, `.ReplyUnknownMethodError()`, `.ReplyError(iface, errorName)`.
- F# gotcha: `async { try ... with ... finally }` không hỗ trợ; `Reader.ReadUInt32` (KHÔNG `ReadUInt`).
