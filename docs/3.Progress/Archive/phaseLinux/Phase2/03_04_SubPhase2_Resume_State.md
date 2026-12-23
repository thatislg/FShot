# RESUME STATE — F-Shot Linux (Phase 2) — Agent session snapshot

> File này ghi trạng thái chính xác để agent ở **session mới** tiếp tục được ngay mà không cần đọc lại toàn bộ context.
> Ngày: 2026-12-19 (session sau 03_03 — **PL2.13 (phần logic thuần) đã hoàn thành**).
> **ƯU TIÊN MỚI:** làm cho **UI chạy & test được trên Linux trước**, các tính năng còn thiếu sẽ **bù dần** sau.

---

## 0. Mục tiêu tổng thể & ĐỔI ƯU TIÊN

Đang port F-Shot (app chụp màn hình, F#/Avalonia/SkiaSharp) sang Linux theo quy trình
`docs/3.Progress/phaseLinux/03_00_Linux_Progress_Overview.md`.

- **Sub-Phase 1 (PL1.01–PL1.09): HOÀN THÀNH 100%.**
- **Sub-Phase 2 (PL2.01–PL2.14): đang làm dở** — đã xong **PL2.01–PL2.13 (phần logic thuần)**.

> ⚠️ **NHẬN THỨC MỚI (quan trọng):** Dù các backend thật đã build xanh, **UI trên Linux VẪN CHƯA DÙNG ĐƯỢC** vì
> `Program.fs` vẫn gọi `LinuxBootstrapStub.create` (ảnh giả). Do đó **thứ tự ưu tiên được đảo lại**:
>
> **1. Làm cho UI chạy & test được trên Linux TRƯỚC** (wire factory tối thiểu, đủ để mở app thật trên X11, xem overlay, chụp, clipboard, phím tắt).
> **2. Các tính năng còn thiếu bù dần sau** (WaylandScreenEnumerator, overlay đa màn hình UI, hotkey portal, D-Bus service).

---

## 1. Môi trường build (QUAN TRỌNG — dùng lại y nguyên)

- **SDK:** `/home/lmo1720/.dotnet/dotnet` (cài **SDK 8.0.428** thỏa `global.json` 8.0.425 qua `latestPatch`).
- **Restore:** cần mạng `nuget.org`. Thread thường chạy `unsandboxed` (mạng có sẵn).
- **Build:** bắt buộc **`-m:1`** (nối tiếp) — restore song song bị race (`_GenerateRestoreProjectPathWalk`).
  ```
  /home/lmo1720/.dotnet/dotnet build src/FShot.Platform.Linux/FShot.Platform.Linux.fsproj -c Debug --nologo --no-restore -m:1
  /home/lmo1720/.dotnet/dotnet test FShot.Linux.slnf -c Debug --nologo -m:1
  ```
- **Test Unix socket** (`UnixSocketSingleInstanceTests`) cần `unsandboxed: true` (sandbox chặn `AF_UNIX`).
- **Đã tạo** `DisableWorkloadResolver.sentinel` trong `~/.dotnet/sdk/8.0.428/`.

### Kết quả test hiện tại: **495 tests**
`FShot.Core.Tests` 263 · `FShot.Rendering.Skia.Tests` 22 · `FShot.UI.Tests` 163 · `FShot.Platform.Linux.Tests` 47 (41 + 6 mới PL2.13).

> ⚠️ **Flaky test pre-existing:** `LinuxStartupTests."AppImage dùng $APPIMAGE và escape khoảng trắng"` — fail khi chạy song song toàn suite, pass khi chạy riêng (race env `APPIMAGE` giữa `LinuxStartupTests` và `SessionDetectorTests`). **Chưa fix** (ngoài phạm vi).

---

## 2. Trạng thái Sub-Phase 2

| Task | Nội dung | Trạng thái |
|:---|:---|:---|
| PL2.01–PL2.10 | Core (session, paths, socket, startup, explorer, notify, clipboard) + X11 (screen, capture, hotkey, overlay) | ✅ build + test |
| PL2.11 | `DbusConnectionManager` + `PortalRequestExecutor` | ✅ build + 5 test |
| PL2.12 | `WaylandPortalCaptureService` + `grim` + `WaylandScreenSliceMapper` | ✅ build + 4 test |
| **PL2.13** | **`WaylandMultiMonitorCoordinator` (phần logic thuần)** | ✅ **build + 6 test (HOÀN THÀNH)** |
| PL2.14 | `WaylandPortalHotkeyService` + D-Bus service `org.fshot.FShot` | ❌ chưa làm |
| *(wire)* | `LinuxPlatformServicesFactory` thay `LinuxBootstrapStub` | ✅ **HOÀN THÀNH (BƯỚC 1)** — X11 wire đầy đủ, Wayland wire tối thiểu, Headless giữ stub |

### PL2.13 đã làm (session này)
File mới `src/FShot.Platform.Linux/Wayland/WaylandMultiMonitorCoordinator.fs` — module **thuần** (pure), unit-test được:
- `sliceComposite (composite: CaptureResult) (screens: ScreenInfo list) : WaylandOverlaySlice list` — cắt ảnh ghép Portal thành N slice (dùng lại `Pixels` gốc, đặt `VirtualBounds = Screen.VirtualBounds`).
- `startSession` / `pointerPressed` / `commitSelection` / `startAnnotation` / `complete` — đồng bộ `OverlayCoordinatorSession` (ActiveSurface handoff, đóng N cửa sổ khi Esc/Copy/Save/Pin).
- Test: `tests/FShot.Platform.Linux.Tests/WaylandMultiMonitorCoordinatorTests.fs` (6 test).

> **CÒN THIẾU của PL2.13 (phần UI):** mở N cửa sổ `CaptureOverlayWindow` FullScreen per-monitor nằm ở `FShot.UI` — chưa tích hợp. Tạm hoãn, ưu tiên thấp hơn "UI chạy được".

---

## 3. KẾ HOẠCH MỚI — "UI trước" (thứ tự đề xuất)

> Nguyên tắc: **bước nào giúp app Linux chạy & test được UI càng sớm càng tốt thì làm trước.**
> X11 là con đường nhanh nhất để UI chạy thật (vì `X11ScreenEnumerator`/`X11CaptureService`/`X11GlobalHotkeyService`/`X11OverlayPositioner` đã xong). Wayland bù dần sau.

### 🎯 BƯỚC 1 (ƯU TIÊN CAO NHẤT): Wire factory tối thiểu để UI chạy thật
> ✅ **ĐÃ XONG (session này).** File mới `src/FShot.Platform.Linux/LinuxPlatformServicesFactory.fs` (module `LinuxPlatformServicesFactory.create(notifications)`):
> - **X11** → `X11ScreenEnumerator` + `X11CaptureService` + `X11GlobalHotkeyService` + `X11OverlayPositioner` (đầy đủ).
> - **Wayland** → `WaylandPortalCaptureService` (grim fallback) + `X11OverlayPositioner` (no-op FullScreen) + `NoopHotkeys`; screen enumerator dùng `WaylandScreenEnumeratorStub` (rỗng, bù ở BƯỚC 3).
> - **Headless** → giữ `LinuxBootstrapStub.create` (CI/test không crash).
> - Dùng chung: `LinuxPlatformPaths` + `LinuxPackageInfo` + `UnixSocketSingleInstanceService` + `LinuxStartupService` + `LinuxFileExplorerService` + `LinuxNotificationService` + `LinuxClipboardService`.
> - `Capabilities` theo display server. `Program.fs` dòng 275 đã đổi sang `LinuxPlatformServicesFactory.create(...)`.
> - Build xanh (`FShot.Platform.Linux` + `FShot.UI`); 47 test Linux pass (2 test Unix socket cần `unsandboxed`).
> - ⚠️ Runtime chỉ **compile-verified** — cần máy Linux desktop thật để test UI (BƯỚC 2).
Tạo `src/FShot.Platform.Linux/LinuxPlatformServicesFactory.fs` (module `LinuxPlatformServicesFactory.create(notifications)`) thay `LinuxBootstrapStub.create`:
- `LinuxSessionDetector.detect().DisplayServer`:
  - **X11** → `X11ScreenEnumerator` + `X11CaptureService` + `X11GlobalHotkeyService` + `X11OverlayPositioner`.
  - **Wayland** → `WaylandPortalCaptureService(screens, connection, Some(GrimFallbackCaptureService(screens)))` + `X11OverlayPositioner` (no-op FullScreen ủy quyền) + hotkey tạm `NoopHotkeys` (bù sau ở PL2.14).
  - **Headless** → giữ stub (để test CI không crash).
- Dùng chung: `LinuxPlatformPaths`, `LinuxPackageInfo`, `UnixSocketSingleInstanceService(paths.RuntimeDir)`, `LinuxStartupService(paths, packageInfo)`, `LinuxFileExplorerService`, `LinuxNotificationService(Some notifications)`, `LinuxClipboardService(displayServer)`.
- `Capabilities` theo display server (X11: `SupportsProgrammaticGlobalHotkeys=true`, `SupportsVirtualDesktopOverlay=true`; Wayland: `SupportsProgrammaticGlobalHotkeys=false`, `RequiresExternalShortcutSetupHint=true`).
- **Sửa `Program.fs` dòng 275** `#else` → `App.Platform <- LinuxPlatformServicesFactory.create(new AvaloniaNotificationService())`.

> ⚠️ **GAP khi wire Wayland:** `WaylandScreenEnumerator` (đọc Avalonia `Screens.All`) **CHƯA TỒN TẠI**. Khi wire, nếu `DisplayServer = Wayland` mà không có screen enumerator thì app không liệt kê được màn hình. **Cách xử lý tối thiểu cho BƯỚC 1:** viết `WaylandScreenEnumerator` đơn giản bọc Avalonia `Screens.All` (lazy — chỉ gọi khi `Application` đã khởi tạo), hoặc tạm rẽ nhánh X11 trước và để Wayland là follow-up. Ưu tiên X11 chạy được trước.

### BƯỚC 2: Test UI thật trên máy Linux desktop (X11 trước)
- Chạy app trên X11, kiểm: overlay mở + hiện ảnh chụp, kéo chọn, toolbar, Copy/Save/Pin, phím tắt toàn cục, clipboard, notification, single-instance.
- Ghi nhận lỗi runtime thực tế (D-Bus, XGrabKey, XGetImage…).

### BƯỚC 3 (bù dần): Wayland hoàn thiện
- `WaylandScreenEnumerator` (Avalonia `Screens.All`).
- Tích hợp UI overlay đa màn hình (phần UI của PL2.13).
- **PL2.14**: `WaylandPortalHotkeyService` + D-Bus service `org.fshot.FShot`.

---

## 4. BÀI HỌC Tmds.DBus.Protocol 0.94.1 (dùng lại cho PL2.14)

1. **`MessageValueReader<T>` = `(Message -> obj -> T)`**; gọi `message.GetBodyReader()` → `Reader` (struct). `ReadUInt32` (KHÔNG `ReadUInt`), `ReadString`, `ReadDictionaryOfStringToVariantValue`, `ReadVariantValue`.
2. **`MessageWriter`/`MessageBuffer` là ref struct** → không `use`, không truyền hàm, không dùng trong `task {}`. Ghi inline qua DU `PortalRequestArgs` (như `PortalRequestExecutor`).
3. **`WatchSignalAsync<T>(sender, path, iface, signal, reader, Action<Notification<T>>, ObserverFlags, bool, object)`**.
4. **D-Bus service (PL2.14):** implement `IPathMethodHandler` (`Path`, `HandlesChildPaths`, `HandleMethodAsync(MethodContext)`); `MethodContext.Request/Connection/CreateReplyWriter(sig)/Reply/ReplyError/ReplyUnknownMethodError/Dispose`; đăng ký `connection.AddMethodHandler(handler)`; request name `connection.RequestNameAsync("org.fshot.FShot", RequestNameOptions.Default)` / `TryRequestNameAsync`.
5. `VariantValue.String/Bool/Byte/UInt` (static factory); `.GetString()` là method instance.
6. **Portal response code:** `0u` Ok, `1u`→`UserCancelled`, `2u`→`CaptureApiNotAvailable` (`PortalProtocol.mapResponseCode`).

---

## 5. Hợp đồng / type chính (reuse, đừng phá)

- `HotkeyAction` = `CaptureGui | CaptureFullScreen | CaptureScreenAtCursor` (`FShot.Core.Domain.Config`).
- `IGlobalHotkeyService.Start(bindings, onTriggered) -> HotkeyRegistrationStatus` (`Registered | PartiallyRegistered | DelegatedToDesktopPortal | UnsupportedByEnvironment`).
- `PlatformServices` / `PlatformCapabilities` (`Platform.fs`); `DisplayServerKind = Win32Desktop|X11|Wayland|Quartz|Headless`.
- `CaptureResult` (`Pixels/Width/Height/Stride/PixelFormat/VirtualBounds/ScaleFactor/ScreenIndex`); `LogicalSelectionToPhysical` xử lý crop.
- `ScreenInfo` (`Index/Name/IsPrimary/VirtualBounds/ScaleFactor`).
- **`PlatformRuntime`** (trong `FShot.UI`) là bridge forward-reference; `App.Platform` ủy quyền sang nó. Đừng bypass.

---

## 6. Quyết định kỹ thuật (đừng phá)

1. `PlatformRuntime` là bridge forward-reference.
2. `$APPIMAGE` đọc eager trong constructor `LinuxStartupService`.
3. `-m:1` bắt buộc cho restore/build.
4. MSBuild condition dùng `$([MSBuild]::IsOSPlatform('Linux'))` (không nháy lồng — MSB4092).
5. `MessageWriter`/`MessageBuffer` ref struct → ghi inline qua DU.
6. SkiaSharp `SKBitmap.Decode` + `Copy(SKColorType.Bgra8888)` để chuẩn hóa PNG → Bgra32.
7. **Thứ tự Compile `FShot.Platform.Linux.fsproj` top-down:** append file mới sau `WaylandMultiMonitorCoordinator.fs`, trước/around `LinuxBootstrapStub.fs`. Factory mới đặt sau cùng.

---

## 7. Việc cần làm tiếp (theo ưu tiên mới)

1. ~~Wire `LinuxPlatformServicesFactory`~~ ✅ ĐÃ XONG.
2. **Test UI thật trên Linux desktop (BƯỚC 2) — ưu tiên cao nhất hiện tại.**
3. Bù dần: `WaylandScreenEnumerator` thật + Wayland overlay UI + PL2.14 (BƯỚC 3).
4. Cập nhật `03_20_SubPhase2_...md` + `03_00_...md` + viết báo cáo `Phase2/`.

> **Giới hạn:** D-Bus/X11/Wayland chỉ **compile-verified**; sandbox headless (không X server / session D-Bus / compositor). Verify runtime cần **máy Linux desktop thật**.
