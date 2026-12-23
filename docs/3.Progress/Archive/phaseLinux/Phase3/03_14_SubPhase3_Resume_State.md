# RESUME STATE — F-Shot Linux (Phase 3) — session snapshot

> File này ghi trạng thái chính xác để agent ở **session mới** tiếp tục ngay mà không cần đọc lại toàn bộ context.
> Ngày: **2026-12-21** — session đóng gói lại, đánh dấu **Phase Linux (Sub-Phase 3) HOÀN TẤT phần đóng gói & phát hành qua `.deb`/`.AppImage`**.
> **KẾT LUẬN:** PL3.01 → PL3.05 **done**. PL3.06/PL3.07 (Flatpak/Flathub) **DEFERRED — không làm**. Sau này tập trung **thêm tính năng mới**, không theo đuổi kênh Flatpak.

---

## 0. Tóm tắt trạng thái Sub-Phase 3 (PL3.01–PL3.07)

| Task | Nội dung | Trạng thái |
|:---|:---|:---|
| **PL3.01** | Reverse-DNS AppID + `WmClass` + bộ icon `hicolor` | ✅ done |
| **PL3.02** | `.desktop` (3 Quick Actions) + `.metainfo.xml` đa ngôn ngữ | ✅ done |
| **PL3.03** | Script `build-appimage.sh` + AppImage chạy OK | ✅ done |
| **PL3.04** | Script `build-deb.sh` (`.deb`) + đồng bộ `--version` | ✅ done |
| **PL3.05** | GitHub Actions Multi-OS CI/CD + workflow Release | ✅ done |
| PL3.06 | Flatpak manifest + `nuget-sources.json` | 🚫 **DEFERRED** |
| PL3.07 | `flatpak-builder-lint` + nộp Flathub | 🚫 **DEFERRED** |

> Tiến độ tổng Linux: **`[28 / 30] (93%)`**, 2 task deferred. Xem [03_00_Linux_Progress_Overview.md](file:///home/lmo1720/LMO-LAB/FShot/docs/3.Progress/phaseLinux/03_00_Linux_Progress_Overview.md).

---

## 1. Việc đã hoàn thành trong session này

### 1.1 Bug fix runtime (2 bug Wayland)

1. **Bug "đứng hình khi đổi setting"** — báo cáo [03_12_SubPhase3_BugInvestigation_SettingsLag.md](file:///home/lmo1720/LMO-LAB/FShot/docs/3.Progress/phaseLinux/Phase3/03_12_SubPhase3_BugInvestigation_SettingsLag.md).
   - Root cause: `WaylandPortalHotkeyService.UpdateBindings` gọi `bindShortcuts` trực tiếp trên UI thread → deadlock async-over-sync (`PortalRequestExecutor.Execute` block bằng `GetAwaiter().GetResult()`).
   - Fix: bọc `bindShortcuts` trong `Task.Run(...)` (mirror `Start`). Commit `204e3b5`.

2. **Bug "apply/save mở lại dialog shortcut hệ thống"** — báo cáo [03_13_SubPhase3_BugFix_ShortcutSettingsReopen.md](file:///home/lmo1720/LMO-LAB/FShot/docs/3.Progress/phaseLinux/Phase3/03_13_SubPhase3_BugFix_ShortcutSettingsReopen.md).
   - Root cause: `applyHotkeyConfig()` luôn gọi `UpdateBindings` → `BindShortcuts` mỗi lần Save (kể cả khi phím không đổi), khiến GNOME GlobalShortcuts portal hiện lại dialog.
   - Fix: thêm `currentBindings`, bỏ qua re-bind khi danh sách phím không đổi (structural equality). Commit `a4e0eed`.

### 1.2 Release

- Bump version **1.0.0 → 1.0.1** (fix bug lag) → tag `v1.0.1` (commit `d44249f`).
- Bump version **1.0.1 → 1.0.2** (fix bug shortcut) → tag `v1.0.2` (commit `f4feb4a`).
- CI (`release.yml`) tự build `.deb`/`.AppImage`/tarball và tạo GitHub Release khi push tag `v*`.

---

## 2. Kết quả build & test (đã chạy thật)

- **Build:** `~/.dotnet/dotnet build FShot.Linux.slnf --no-restore -c Release -v m -m:1 -nodeReuse:false` → **0 error** (1 warning `FS0988` có sẵn ở `FShot.UI.Tests`).
- **Test Linux:** `~/.dotnet/dotnet test tests/FShot.Platform.Linux.Tests/... --no-restore -c Release -m:1 -nodeReuse:false` → **61/61 passed**.
- **Verify trên máy thật (user):** cài `fshot_1.0.2_amd64.deb` → `fshot --version` = `FShot 1.0.2`, `dpkg -l fshot` = `1.0.2`; hết hiện tượng lag khi lưu setting.

---

## 3. VẤN ĐỀ CÒN TỒN ĐỌNG

### 3.1 🚫 PL3.06/PL3.07 (Flatpak/Flathub) — DEFERRED
- **Quyết định user:** không làm kênh Flatpak/Flathub; chỉ phát hành `.deb` + `.AppImage` qua CI.
- **Ghi chú tương lai:** sẽ tập trung **thêm tính năng mới**, không quay lại Flatpak. Nếu sau này cần, xem [03_30](file:///home/lmo1720/LMO-LAB/FShot/docs/3.Progress/phaseLinux/03_30_SubPhase3_Linux_Packaging_And_Store_Progress.md) mục Epic L10 (đã soạn sẵn checklist `finish-args` Least Privilege + `nuget-sources.json`).
- Lưu ý AppId `org.fshot.FShot` ≠ domain `io.github.thatislg.FShot` — chỉ cần xử lý nếu nộp Flathub.

### 3.2 ⚠️ Wayland `app_id` chưa đồng bộ
- Avalonia 12.1.2 chưa có backend `Avalonia.Wayland` (chỉ `Avalonia.X11`). Đồng bộ sau khi thêm backend.

### 3.3 ⬜ Verify AppImage FUSE/autostart trên máy sạch
- Chưa kiểm thử trên máy không có .NET SDK (FUSE mount read-only + autostart AppImage).

---

## 4. Trạng thái hoàn tất — kế hoạch tiếp theo

> **Phase Linux (Sub-Phase 3) coi như HOÀN TẤT** ở mức phát hành qua `.deb`/`.AppImage`. Không còn task bắt buộc nào trong phạm vi đóng gói Linux.

**Hướng tiếp theo (ngoài phạm vi Flatpak):** thêm tính năng mới cho F-Shot (sẽ tạo phase/task mới riêng).

---

## 5. Môi trường build (dùng lại y nguyên — đừng phá)

- **SDK:** `~/.dotnet/dotnet` (8.0.428, theo `global.json` 8.0.425 rollForward). System `dotnet` 10.0.116 **KHÔNG dùng**.
- **Build:** `~/.dotnet/dotnet build FShot.Linux.slnf --no-restore -c Release -v m -m:1 -nodeReuse:false`.
- **Publish:** `~/.dotnet/dotnet publish src/FShot.UI/FShot.UI.fsproj -f net8.0 -c Release -r linux-x64 --self-contained true`.
- **Test:** `~/.dotnet/dotnet test tests/FShot.Platform.Linux.Tests/FShot.Platform.Linux.Tests.fsproj --no-restore -c Release -m:1 -nodeReuse:false`.
- **Terminal hạn chế:** KHÔNG dùng shell substitution (`$VAR`, `$(...)`, backticks, `<(...)`, pipe to `head`/`tail`).

---

## 6. Quy ước / kiến thức đã chốt (reuse, đừng đoán)

- **AppId = `org.fshot.FShot`** (D-Bus bus name, autostart, notification, test).
- **Binary name:** publish ra `FShot.UI` → script đổi thành `fshot` (`Exec=fshot`).
- **Version:** đọc từ `<Version>` trong `FShot.UI.fsproj`; `--version` đọc `Assembly.GetEntryAssembly().GetName().Version` (đã đồng bộ). Hiện tại = **1.0.2**.
- **Tmds.DBus.Protocol + `PortalRequestExecutor` = async-over-sync** (`GetAwaiter().GetResult()`): bắt buộc chạy trên threadpool (`Task.Run`), KHÔNG bao giờ trên UI thread.
- **GlobalShortcuts portal `BindShortcuts` có side effect UI (GNOME hiện dialog):** KHÔNG gọi lại khi phím không đổi — track `currentBindings` + so sánh structural equality trước khi rebind.

---

## 7. Git state (khi kết thúc session này)

- Đã commit patch + version bump + tag trong session này: `204e3b5`, `a4e0eed` (fix), `d44249f`, `f4feb4a` (bump), tag `v1.0.1`, `v1.0.2`.
- File cần commit nốt (doc tiến độ): `docs/3.Progress/phaseLinux/03_00_*.md`, `docs/3.Progress/phaseLinux/Phase3/03_10_*.md`, `03_11_*.md`, `03_12_*.md`, + Resume này (`03_14`).
