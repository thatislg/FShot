# BÁO CÁO ĐIỀU TRA — Bug: đổi setting trên Linux khiến F-Shot đứng hình & không tắt được

> Ngày: 2026-12-21.
> Loại: Bug runtime (Wayland), phát hiện sau khi hoàn tất PL3.05 (CI/CD Linux).
> Trạng thái: **Đã xác định root cause + đã áp patch sơ bộ, CHƯA build/test lại** (xem mục 6).

---

## 1. Triệu chứng (báo cáo từ user)

- Đang chạy F-Shot trên Linux, mở cửa sổ **Settings**, **đổi một setting bất kỳ** (ví dụ màu, phím tắt, ngôn ngữ…).
- Sau khi bấm **Apply/Save**, F-Shot **tự nhiên lag / đứng hình**.
- **Không tắt được** app (cửa sổ không phản hồi sự kiện đóng, phải kill process bằng tay).

---

## 2. Luồng code được kích hoạt khi bấm Apply/Save

`SettingsWindow.Save` (UI thread) →
1. `ConfigStore.trySaveConfig` — ghi JSON (nhanh, không block).
2. `TryApplyRuntime()` → `ConfigRuntime.apply()` → `App.ApplyConfigAfterSave()`:
   - `ConfigStore.loadSnapshot()` — đọc JSON (nhanh).
   - `applyHotkeyConfig()` → `App.Platform.Hotkeys.UpdateBindings(bindings)` ← **nghi vấn chính**.
   - `Localizer.applySetting` — đổi ngôn ngữ (nhanh).
   - `Startup.SetEnabledAsync(...) |> Async.RunSynchronously` — ghi file autostart (đã loại trừ, xem mục 4).

Toàn bộ chạy **đồng bộ trên UI thread** của Avalonia.

---

## 3. Root cause (đã xác nhận)

**File:** `src/FShot.Platform.Linux/Wayland/WaylandPortalHotkeyService.fs`

Interface `IGlobalHotkeyService` có 2 phương thức liên quan:

- `Start(...)` — **đã** bọc handshake D-Bus trong `Task.Run(...).GetAwaiter().GetResult()` (dòng 208), nên chạy trên threadpool → không deadlock.
- `UpdateBindings(...)` — gọi **trực tiếp** `bindShortcuts conn session bindings` **trên thread hiện tại** (UI thread khi từ Settings) → **deadlock**.

Cơ chế deadlock:

- `bindShortcuts` → `PortalRequestExecutor.Execute` (`src/FShot.Platform.Linux/Dbus/PortalRequestExecutor.fs`) block bằng:
  - dòng 81: `connection.WatchSignalAsync(...) |> fun vt -> vt.GetAwaiter().GetResult()`
  - dòng 107: `connection.CallMethodAsync(message).GetAwaiter().GetResult()`
  - dòng 110: `tcs.Task.Wait(timeoutMs)`
- Khi các `.GetAwaiter().GetResult()` chạy trên UI thread (có `SynchronizationContext` của Avalonia), continuation của `WatchSignalAsync`/`CallMethodAsync` cần post trở lại UI thread, nhưng UI thread đang bị block chờ → **deadlock** → app đứng hình, không xử lý được sự kiện đóng cửa sổ.

Chính comment trong code đã cảnh báo điều này (dòng 169-172, trong `startInternal`):

> `PortalRequestExecutor.Execute` await synchronously — nếu chạy trên UI thread sẽ deadlock (continuation ... chờ UI thread trong khi UI thread đang block).

`Start` đã tuân thủ đúng, nhưng `UpdateBindings` **bỏ sót**.

### Phạm vi ảnh hưởng
- **Chỉ ảnh hưởng Wayland** (dùng `WaylandPortalHotkeyService`). Trên **X11** (`X11GlobalHotkeyService.UpdateBindings` → `grabBindings` dùng `XGrabKey`/`XSync`, nhanh, không deadlock) → **không bị**.

---

## 4. Các nghi vấn đã loại trừ (không phải nguyên nhân)

| Nghi vấn | Kết luận |
|:---|:---|
| `Startup.SetEnabledAsync(...) |> Async.RunSynchronously` (App.axaml.fs dòng 414) | **Không phải.** `LinuxStartupService.SetEnabledAsync` chỉ là `async { ... }` chứa thao tác file **đồng bộ** (không có `let!`/`do!` await capture SyncContext) → `RunSynchronously` chạy inline, không deadlock. |
| `ConfigStore.trySaveConfig` / `writeAtomic` | **Không phải.** Ghi file nhỏ, nhanh, không await. |
| X11 `XGrabKey` block | **Không phải nguồn gốc deadlock** cho triệu chứng này (X11 không dùng Portal D-Bus). Cần lưu ý riêng về thread-safety Xlib nếu sau này thấy crash, nhưng không phải bug này. |

---

## 5. Patch đã áp dụng (sơ bộ)

Sửa `UpdateBindings` để bọc `bindShortcuts` trong `Task.Run(...)`, mirror đúng pattern của `Start`:

```fsharp
member this.UpdateBindings(bindings) =
    if disposed then
        HotkeyRegistrationStatus.UnsupportedByEnvironment "disposed"
    else
        match connection, sessionHandle with
        | Some conn, Some session ->
            // Chạy BindShortcuts trên threadpool (giống Start/startInternal) để tránh
            // deadlock async-over-sync trên UI thread.
            let result =
                Task.Run(fun () -> bindShortcuts conn session bindings)
                    .GetAwaiter().GetResult()
            match result with
            | Ok () -> HotkeyRegistrationStatus.DelegatedToDesktopPortal
            | Error reason -> HotkeyRegistrationStatus.UnsupportedByEnvironment reason
        | _ ->
            HotkeyRegistrationStatus.UnsupportedByEnvironment "not started"
```

> File đã được sửa: `src/FShot.Platform.Linux/Wayland/WaylandPortalHotkeyService.fs`.

---

## 6. Trạng thái hiện tại & việc cần làm tiếp (session sau)

**Chưa hoàn tất việc xác nhận:**
- ⚠️ **Build chưa chạy lại được** — terminal trả `authorization channel closed` khi build `FShot.Linux.slnf`, nên **chưa xác nhận patch compile/không phá test**.

**Việc cần làm ở session mới:**
1. Build lại: `~/.dotnet/dotnet build FShot.Linux.slnf --no-restore -c Release -v m -m:1 -nodeReuse:false`.
2. Chạy test Linux (đặc biệt test liên quan `WaylandPortalHotkeyService` nếu có): `~/.dotnet/dotnet test tests/FShot.Platform.Linux.Tests/FShot.Platform.Linux.Tests.fsproj --no-restore -c Release -m:1 -nodeReuse:false` (cần `unsandboxed: true` cho 2 test Unix socket).
3. Cân nhắc **fix thêm cho an toàn dài hạn** (tùy user): đưa luồng `ApplyConfigAfterSave` chạy trên threadpool thay vì UI thread, để tránh mọi `async-over-sync`/block khác tái diễn. (Đây là cải tiến phòng ngừa, KHÔNG bắt buộc cho bug này.)
4. Commit riêng patch này (tách khỏi các commit CI/CD trước).

---

## 7. Files liên quan

- `src/FShot.Platform.Linux/Wayland/WaylandPortalHotkeyService.fs` — **đã sửa** (root cause).
- `src/FShot.Platform.Linux/Dbus/PortalRequestExecutor.fs` — nơi block `.GetAwaiter().GetResult()` (không sửa, chỉ đọc).
- `src/FShot.UI/App.axaml.fs` — `ApplyConfigAfterSave` / `applyHotkeyConfig` (luồng gọi, không sửa).
- `src/FShot.Platform.Linux/X11/X11GlobalHotkeyService.fs` — đối chiếu (X11 không bị).

---

## 8. Ghi chú tái sử dụng (đừng đoán lại)

- **Tmds.DBus.Protocol** + `PortalRequestExecutor` là **async-over-sync** (`GetAwaiter().GetResult()`): BẮT BUỘC chạy trên threadpool, KHÔNG bao giờ trên UI thread. Bất kỳ ai gọi `bindShortcuts`/`createSession`/`Execute` đều phải bọc `Task.Run`.
- `IGlobalHotkeyService.UpdateBindings` là entrypoint được gọi từ UI thread (Settings) → phải an toàn với thread.
