# RESUME STATE — F-Shot Linux (Phase 3 / Sub-Phase 3) — Agent session snapshot

> File này ghi trạng thái chính xác để agent ở **session mới** tiếp tục ngay mà không cần đọc lại toàn bộ context.
> Ngày: 2026-12-21 (session kết thúc sau khi hoàn thành **PL3.01 + PL3.02 + PL3.03**).
> **ƯU TIÊN HIỆN TẠI:** Sub-Phase 3 đã xong 3/7 task. Còn lại: PL3.04 (.deb), PL3.05 (CI/CD), PL3.06 (Flatpak), PL3.07 (Flathub).

---

## 0. Tóm tắt trạng thái Sub-Phase 3 (PL3.01–PL3.07)

| Task | Nội dung | Trạng thái |
|:---|:---|:---|
| **PL3.01** | Reverse-DNS AppID + `WmClass` + bộ icon `hicolor` | ✅ done |
| **PL3.02** | `.desktop` (3 Quick Actions) + `.metainfo.xml` đa ngôn ngữ | ✅ done |
| **PL3.03** | Script `build-appimage.sh` + AppImage chạy OK | ✅ done |
| PL3.04 | Script `build-deb.sh` (.deb) | ⬜ chưa làm |
| PL3.05 | GitHub Actions Multi-OS CI/CD | ⬜ chưa làm |
| PL3.06 | Flatpak manifest + `nuget-sources.json` | ⬜ chưa làm |
| PL3.07 | `flatpak-builder-lint` + nộp Flathub | ⬜ chưa làm |

> Tiến độ tổng Linux: **`[26 / 30] (87%)`** — xem [03_00_Linux_Progress_Overview.md](file:///home/lmo1720/LMO-LAB/FShot/docs/3.Progress/phaseLinux/03_00_Linux_Progress_Overview.md).

---

## 1. Việc đã hoàn thành (PL3.01 → PL3.03)

### Files mới
1. `packaging/linux/desktop/org.fshot.FShot.desktop` — Desktop Entry (3 `[Desktop Action]` CaptureGui/CaptureFull/OpenConfig, đa ngôn ngữ vi/en/ja, `StartupWMClass=org.fshot.FShot`).
2. `packaging/linux/desktop/org.fshot.FShot.metainfo.xml` — AppStream đa ngôn ngữ (chuyển thể từ `store/listing/`), `<launchable>`, `<content_rating oars-1.1>`, `<developer id="org.fshot">`, `<releases>`.
3. `assets/icons/generate_hicolor_icons.py` — sinh 9 kích cỡ (16/24/32/48/64/96/128/256/512) vào `packaging/linux/icons/hicolor/<size>x<size>/apps/org.fshot.FShot.png`.
4. `packaging/linux/icons/hicolor/` — bộ icon đã sinh (9 file PNG).
5. `packaging/linux/appimage/build-appimage.sh` — script đóng gói AppImage (5 bước).

### Files sửa
6. `src/FShot.UI/Program.fs` — thêm `.With(Avalonia.X11PlatformOptions(WmClass = "org.fshot.FShot"))` (gác `#if LINUX`).
7. `.gitignore` — thêm `packaging/linux/appimage/*.AppImage`, `.build/`, `packaging/linux/deb/*.deb`, `.build/`.

### Kết quả validate/build/test (đã chạy thật)
- `desktop-file-validate` → 0 lỗi (1 hint vô hại: 2 main category).
- `appstreamcli validate --pedantic` → **"Validation was successful"** (1 warning `cid-contains-uppercase-letter` do chữ `F` hoa — vô hại với reverse-DNS `org.fshot`).
- `build-appimage.sh x86_64` → `FShot-1.0.0-x86_64.AppImage` (43 MB squashfs); appimagetool validate AppStream → "Validation was successful".
- Chạy `.AppImage --version` → `FShot 0.1.0` (hoạt động qua FUSE mount).
- `dotnet build FShot.Linux.slnf --no-restore` → 0 error; `dotnet test` → 61 passed (đã xác nhận ở session trước).

---

## 2. VẤN ĐỀ CÒN TỒN ĐỌNG (cần xử lý ở session sau)

### 2.1 ⚠️ Lệch version (`--version` = `0.1.0` ≠ `<Version>` = `1.0.0`)
- `--version` in `FShot 0.1.0` từ chuỗi **hardcode** ở `src/FShot.UI/Cli/CliArguments.fs:165` (`printfn "FShot 0.1.0"`).
- Trong khi `<Version>1.0.0</Version>` ở `FShot.UI.fsproj`, và `<release version="1.0.0">` trong metainfo.
- **Chưa sửa.** Quyết định: nên đồng bộ `--version` về `1.0.0` (hoặc đọc từ `Assembly.GetName().Version`) trước khi phát hành.

### 2.2 ⚠️ AppId `org.fshot.FShot` ≠ domain đã xác minh trên Flathub
- Tài khoản GitHub là `thatislg` (remote `https://github.com/thatislg/FShot.git`).
- Flathub yêu cầu AppId khớp domain đã xác minh → cần `io.github.thatislg.FShot` khi nộp thật.
- **Quyết định cần user xác nhận trước PL3.06/PL3.07.** Hiện toàn bộ code dùng `org.fshot.FShot` (D-Bus bus name, autostart `appId`, notification `app_icon`, test) — đổi sẽ phá vỡ nhất quán, cần cân nhắc.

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
> Tức: ưu tiên **PL3.04 (.deb)** + **PL3.05 (GitHub Actions)** trước, để pipeline CI tự build `.deb` và tải về máy cài qua `apt`.

### Thứ tự ưu tiên (session sau)
1. **PL3.04** — `packaging/linux/deb/build-deb.sh`: đóng gói publish self-contained vào `/usr/lib/fshot/` (hoặc `/opt/fshot/`), symlink `/usr/bin/fshot`, cài `.desktop`/icon/metainfo, `DEBIAN/control` (`Architecture`, `Depends: libc6, libfontconfig1, libx11-6, libxext6, libxrandr2`, `Recommends: xdg-desktop-portal, wl-clipboard | xclip, libayatana-appindicator3-1 | libappindicator3-1`), quyền `0755`/`0644`.
   - Tool có sẵn: `dpkg-deb`. `lintian` **MISSING** (chưa cài — cần `sudo apt install lintian` hoặc bỏ qua bước lint).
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
- File cần commit: `assets/icons/generate_hicolor_icons.py`, `packaging/linux/desktop/*`, `packaging/linux/icons/hicolor/*`, `packaging/linux/appimage/build-appimage.sh`, `src/FShot.UI/Program.fs`, `.gitignore`, `docs/3.Progress/phaseLinux/03_00_*.md`, `docs/3.Progress/phaseLinux/03_30_*.md`, + Resume này.
- Không commit: `packaging/linux/appimage/*.AppImage`, `packaging/linux/appimage/.build/` (đã ignore).
