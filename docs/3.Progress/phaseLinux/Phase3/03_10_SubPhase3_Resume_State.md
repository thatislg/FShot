# RESUME STATE — F-Shot Linux (Phase 3 / Sub-Phase 3) — Agent session snapshot

> File này ghi trạng thái chính xác để agent ở **session mới** tiếp tục ngay mà không cần đọc lại toàn bộ context.
> Ngày: 2026-12-21 (session kết thúc sau khi hoàn thành **PL3.01 → PL3.04**).
> **ƯU TIÊN HIỆN TẠI:** Sub-Phase 3 đã xong 4/7 task. Còn lại: PL3.05 (CI/CD), PL3.06 (Flatpak), PL3.07 (Flathub).

---

## 0. Tóm tắt trạng thái Sub-Phase 3 (PL3.01–PL3.07)

| Task | Nội dung | Trạng thái |
|:---|:---|:---|
| **PL3.01** | Reverse-DNS AppID + `WmClass` + bộ icon `hicolor` | ✅ done |
| **PL3.02** | `.desktop` (3 Quick Actions) + `.metainfo.xml` đa ngôn ngữ | ✅ done |
| **PL3.03** | Script `build-appimage.sh` + AppImage chạy OK | ✅ done |
| **PL3.04** | Script `build-deb.sh` (.deb) | ✅ done |
| PL3.05 | GitHub Actions Multi-OS CI/CD | ⬜ chưa làm |
| PL3.06 | Flatpak manifest + `nuget-sources.json` | ⬜ chưa làm |
| PL3.07 | `flatpak-builder-lint` + nộp Flathub | ⬜ chưa làm |

> Tiến độ tổng Linux: **`[27 / 30] (90%)`** — xem [03_00_Linux_Progress_Overview.md](file:///home/lmo1720/LMO-LAB/FShot/docs/3.Progress/phaseLinux/03_00_Linux_Progress_Overview.md).

---

## 1. Việc đã hoàn thành (PL3.01 → PL3.03)

### Files mới
1. `packaging/linux/desktop/org.fshot.FShot.desktop` — Desktop Entry (3 `[Desktop Action]` CaptureGui/CaptureFull/OpenConfig, đa ngôn ngữ vi/en/ja, `StartupWMClass=org.fshot.FShot`).
2. `packaging/linux/desktop/org.fshot.FShot.metainfo.xml` — AppStream đa ngôn ngữ (chuyển thể từ `store/listing/`), `<launchable>`, `<content_rating oars-1.1>`, `<developer id="org.fshot">`, `<releases>`.
3. `assets/icons/generate_hicolor_icons.py` — sinh 9 kích cỡ (16/24/32/48/64/96/128/256/512) vào `packaging/linux/icons/hicolor/<size>x<size>/apps/org.fshot.FShot.png`.
4. `packaging/linux/icons/hicolor/` — bộ icon đã sinh (9 file PNG).
5. `packaging/linux/appimage/build-appimage.sh` — script đóng gói AppImage (5 bước).
6. `packaging/linux/deb/build-deb.sh` — script đóng gói `.deb` (5 bước, PL3.04).

### Files sửa
7. `src/FShot.UI/Program.fs` — thêm `.With(Avalonia.X11PlatformOptions(WmClass = "org.fshot.FShot"))` (gác `#if LINUX`).
8. `src/FShot.UI/Cli/CliArguments.fs` — thay hardcode `printfn "FShot 0.1.0"` bằng `displayVersion()` đọc từ `Assembly.GetEntryAssembly().GetName().Version` (PL3.04 — đồng bộ `--version` về `1.0.0`).
9. `.gitignore` — thêm `packaging/linux/appimage/*.AppImage`, `.build/`, `packaging/linux/deb/*.deb`, `.build/`.

### Kết quả validate/build/test (đã chạy thật)
- `desktop-file-validate` → 0 lỗi (1 hint vô hại: 2 main category).
- `appstreamcli validate --pedantic` → **"Validation was successful"** (1 warning `cid-contains-uppercase-letter` do chữ `F` hoa — vô hại với reverse-DNS `org.fshot`).
- `build-appimage.sh x86_64` → `FShot-1.0.0-x86_64.AppImage` (43 MB squashfs); appimagetool validate AppStream → "Validation was successful".
- Chạy `.AppImage --version` → `FShot 0.1.0` (hoạt động qua FUSE mount). *(đã sửa ở PL3.04 — giờ in `FShot 1.0.0`)*
- `build-deb.sh amd64` → `fshot_1.0.0_amd64.deb` (35.7 MB); `dpkg-deb --info`/`--contents` xác nhận đủ binary 0755, symlink `/usr/bin/fshot`, `.desktop`/metainfo/icon root:root; publish binary chạy `--version` → `FShot 1.0.0`.
- `dotnet build FShot.Linux.slnf --no-restore -c Release` → 0 error. (Debug build lỗi sẵn có ở `Program.fs` `WithDeveloperTools` — `AvaloniaUI.DiagnosticsSupport` 2.2.3 không expose member này trên Avalonia 12.1.2; KHÔNG liên quan task này, packaging dùng Release.)
- `dotnet test FShot.Platform.Linux.Tests -c Release` → 60 passed / 1 fail (`LinuxStartupTests.AppImage dùng $APPIMAGE và escape khoảng trắng` — fail sẵn có, không liên quan PL3.04).

---

## 2. VẤN ĐỀ CÒN TỒN ĐỌNG (cần xử lý ở session sau)

### 2.1 ✅ Đã xử lý (PL3.04): Lệch version (`--version`)
- Đã thay hardcode `printfn "FShot 0.1.0"` bằng `displayVersion()` đọc `Assembly.GetEntryAssembly().GetName().Version` trong `CliArguments.fs`. Giờ `--version` → `FShot 1.0.0` khớp `<Version>1.0.0</Version>`.
- **Quyết định user:** "Có đồng bộ" → đã đồng bộ (đọc từ assembly, không hardcode).

### 2.2 ⚠️ AppId `org.fshot.FShot` ≠ domain đã xác minh trên Flathub
- Tài khoản GitHub là `thatislg` (remote `https://github.com/thatislg/FShot.git`).
- Flathub yêu cầu AppId khớp domain đã xác minh → cần `io.github.thatislg.FShot` khi nộp thật.
- **Quyết định user:** "AppID cuối cùng là lưu file deb trên Github và tải về dùng mỗi lần sau khi deploy qua CI/CD" → nghĩa là KHÔNG đổi AppId ngay; giữ `org.fshot.FShot` để nhất quán với code/D-Bus/test hiện có, và ưu tiên pipeline CI/CD build `.deb` lưu lên GitHub Releases rồi tải về máy cài. **Chỉ bắt buộc quyết định AppId nộp Flathub trước PL3.07.**

### 2.3 ⚠️ Wayland `app_id` chưa đồng bộ
- Avalonia 12.1.2 không có backend `Avalonia.Wayland` trong dependency (chỉ `Avalonia.X11`).
- `X11PlatformOptions.WmClass` đã set, nhưng Wayland `app_id` hiện do Avalonia tự đặt theo assembly. Đồng bộ sau khi thêm backend Wayland.

### 2.4 ⬜ Verify AppImage FUSE/autostart trên máy sạch (chưa làm)
- Môi trường hiện tại có .NET 8 SDK nên chưa verify được 2 mục: (a) FShotLog không lỗi read-only trên FUSE mount, (b) autostart `.desktop` trỏ đúng file `.AppImage` gốc.

### 2.5 ⚠️ 2 test Unix socket fail `Permission denied` trong sandbox
- `UnixSocketSingleInstanceTests` fail do seccomp chặn `AddressFamily.Unix`. Chạy `unsandboxed: true` → 61 passed. Là hạn chế môi trường, KHÔNG phải lỗi code.

---

## 3. MỤC TIÊU TIẾP THEO (đã chốt với user)

> **User chốt:** "Mục tiêu sẽ là build deb qua CI/CD tải deb về máy cài."
> Tức: **PL3.04 (.deb) đã xong** — ưu tiên kế tiếp là **PL3.05 (GitHub Actions)** để pipeline CI tự build `.deb` lưu lên GitHub Releases, tải về máy cài qua `apt`.

### Thứ tự ưu tiên (session sau)
1. ~~**PL3.04**~~ ✅ ĐÃ XONG — `packaging/linux/deb/build-deb.sh`.
2. **PL3.05** — `.github/workflows/`: job `ubuntu-latest` (`xvfb-run -a dotnet test FShot.Linux.slnf -c Release`), job `windows-latest` regression, và workflow Release gắn tag `v*` xuất artifact `.deb`/`.AppImage`/`.tar.gz` (đây là chỗ "tải deb về máy").
3. **PL3.06** — Flatpak manifest + `nuget-sources.json`.
4. **PL3.07** — `flatpak-builder-lint` + nộp Flathub (chờ quyết định AppId ở 2.2).

---

## 4. Môi trường build (dùng lại y nguyên — đừng phá)

- **SDK:** `~/.dotnet/dotnet` (8.0.428, đặt theo `global.json` 8.0.425 rollForward). System `dotnet` 10.0.116 **KHÔNG dùng**.
- **Build:** `~/.dotnet/dotnet build FShot.Linux.slnf --no-restore -v m -m:1 -nodeReuse:false` (`-m:1`/`-nodeReuse:false` bắt buộc).
- **Publish (AppImage/deb):** `~/.dotnet/dotnet publish src/FShot.UI/FShot.UI.fsproj -f net8.0 -c Release -r linux-x64 --self-contained true`.
- **Test Linux:** `~/.dotnet/dotnet test tests/FShot.Platform.Linux.Tests/FShot.Platform.Linux.Tests.fsproj --no-restore -m:1 -nodeReuse:60false` (cần `unsandboxed: true` để 2 test Unix socket không fail `Permission denied`).
- **Terminal hạn chế:** KHÔNG dùng shell substitution (`$VAR`, `$(...)`, backticks, `<(...)`, pipe to `head`/`tail`). Dùng `head_lines`/`tail_lines` hoặc resolve giá trị thủ công.
- **Tool có sẵn:** `dpkg-deb`, `appstreamcli`, `desktop-file-validate`, `flatpak`, `flatpak-builder`, `wget`, `curl`, `appimagetool` (đã tải vào `packaging/linux/appimage/.build/`).
- **Tool MISSING:** `lintian` (deb lint), `appimagetool` global (dùng bản local trong `.build/`).

---

## 5. Quy ước / kiến thức đã chốt (reuse, đừng đoán)

- **AppId = `org.fshot.FShot`** dùng nhất quán ở: `FShotDbusService.fs` (busName `org.fshot.FShot`, objectPath `/org/fshot/FShot`), `LinuxStartupService.fs` (`appId`), `LinuxNotificationService.fs` (`app_icon`), nhiều test.
- **Avalonia API:** `Avalonia.X11PlatformOptions(WmClass = ...)` (KHÔNG phải `Avalonia.X11.X11PlatformOptions`). `Avalonia.FreeDesktop.dll` trong 12.1.2 chỉ có FileChooser portal + StatusNotifierItem, KHÔNG có `WaylandPlatformOptions`.
- **Binary name:** publish ra `FShot.UI` (fsproj KHÔNG đặt `<AssemblyName>`), script đổi thành `fshot` (đúng `Exec=fshot`).
- **Tmds.DBus.Protocol 0.94.1:** xem resume Phase2 `03_09_SubPhase2_Resume_State.md` mục 5 để reuse API (đã chốt kỹ).
- **Icon:** giữ bộ hicolor riêng cho Linux (sinh từ `FShot-AppIcon-1024.png`), KHÔNG đụng bộ MSIX `FShot.Packaging/Images/`.
- **Version:** `<Version>` trong `FShot.UI.fsproj` = `1.0.0`; script AppImage đọc version từ đó qua `grep -oP '(?<=<Version>)[^<]+'`.

---

## 6. Git state (khi kết thúc session này)

- Chưa commit (agent sẽ commit ngay sau khi ghi file này).
- File cần commit: `assets/icons/generate_hicolor_icons.py`, `packaging/linux/desktop/*`, `packaging/linux/icons/hicolor/*`, `packaging/linux/appimage/build-appimage.sh`, `packaging/linux/deb/build-deb.sh`, `src/FShot.UI/Program.fs`, `src/FShot.UI/Cli/CliArguments.fs`, `.gitignore`, `docs/3.Progress/phaseLinux/03_00_*.md`, `docs/3.Progress/phaseLinux/03_30_*.md`, + Resume này.
- Không commit: `packaging/linux/appimage/*.AppImage`, `packaging/linux/appimage/.build/`, `packaging/linux/deb/*.deb`, `packaging/linux/deb/.build/` (đã ignore).
