# RESUME STATE — F-Shot Linux (Phase 3) — Agent session snapshot

> File này ghi trạng thái chính xác để agent ở **session mới** tiếp tục ngay mà không cần đọc lại toàn bộ context.
> Ngày: 2026-12-21 (session sau 03_10 — **PL3.04 đã hoàn thành code + build + verify cấu trúc `.deb`; đồng bộ `--version` về `1.0.0`**).
> **ƯU TIÊN HIỆN TẠI:** Sub-Phase 3 đã xong **4/7 task**. Còn lại: **PL3.05** (GitHub Actions Multi-OS CI/CD — đây là chỗ "tải `.deb` về máy"), **PL3.06** (Flatpak), **PL3.07** (Flathub).

---

## 0. Tóm tắt trạng thái Sub-Phase 3 (PL3.01–PL3.07)

| Task | Nội dung | Trạng thái |
|:---|:---|:---|
| **PL3.01** | Reverse-DNS AppID + `WmClass` + bộ icon `hicolor` | ✅ done |
| **PL3.02** | `.desktop` (3 Quick Actions) + `.metainfo.xml` đa ngôn ngữ | ✅ done |
| **PL3.03** | Script `build-appimage.sh` + AppImage chạy OK | ✅ done |
| **PL3.04** | Script `build-deb.sh` (`.deb`) + đồng bộ `--version` | ✅ done |
| PL3.05 | GitHub Actions Multi-OS CI/CD | ⬜ chưa làm |
| PL3.06 | Flatpak manifest + `nuget-sources.json` | ⬜ chưa làm |
| PL3.07 | `flatpak-builder-lint` + nộp Flathub | ⬜ chưa làm |

> Tiến độ tổng Linux: **`[27 / 30] (90%)`** — xem [03_00_Linux_Progress_Overview.md](file:///home/lmo1720/LMO-LAB/FShot/docs/3.Progress/phaseLinux/03_00_Linux_Progress_Overview.md).

---

## 1. Việc đã hoàn thành trong session này (PL3.04)

### Files mới
1. **`packaging/linux/deb/build-deb.sh`** — script đóng gói `.deb` (5 bước, bắt chước `build-appimage.sh`):
   - **Bước 1** `dotnet publish` self-contained (`-f net8.0 -c Release -r <rid> --self-contained true -p:PublishDir=...`).
   - **Bước 2** dựng cây gói dpkg: binary vào `/usr/lib/fshot/fshot` (đổi từ `FShot.UI` → `fshot`), symlink `/usr/bin/fshot -> ../lib/fshot/fshot`, toàn bộ managed DLL + native `.so` vào `/usr/lib/fshot/`.
   - **Bước 3** tài sản desktop: icon hicolor → `/usr/share/icons/hicolor/`, `.desktop` → `/usr/share/applications/`, metainfo → `/usr/share/metainfo/`.
   - **Bước 4** viết `DEBIAN/control` (xem chi tiết bên dưới).
   - **Bước 5** chuẩn hóa quyền (`find -type d -exec chmod 0755`, `-type f -exec chmod 0644`, binary 0755) + `dpkg-deb --root-owner-group --build` (ép `root:root` bất kể uid người build).
   - **`DEBIAN/control` chốt:** `Package: fshot`, `Version: <từ fsproj>`, `Section: graphics`, `Priority: optional`, `Architecture: amd64|arm64`, `Depends: libc6, libfontconfig1, libx11-6, libxext6, libxrandr2`, `Recommends: xdg-desktop-portal, wl-clipboard | xclip, libayatana-appindicator3-1 | libappindicator3-1`, `Maintainer: LMO-LAB <thatislg@users.noreply.github.com>`, `Homepage: https://github.com/thatislg/FShot`.
   - **Kiến trúc:** `amd64|x86_64` → `linux-x64`/`amd64`; `arm64|aarch64` → `linux-arm64`/`arm64`.

### Files sửa
2. **`src/FShot.UI/Cli/CliArguments.fs`** — đồng bộ `--version` (Resume 2.1, quyết định user "Có đồng bộ"):
   - Thêm `CliParser.displayVersion()` đọc `Assembly.GetEntryAssembly().GetName().Version` → format `"%d.%d.%d"`.
   - Thay hardcode `printfn "FShot 0.1.0"` bằng `printfn "FShot %s" (displayVersion ())`. Giờ `--version` → **`FShot 1.0.0`** khớp `<Version>1.0.0</Version>`.

### Files cũ đã có từ PL3.01–PL3.03 (không đụng session này)
3. `packaging/linux/desktop/org.fshot.FShot.desktop` + `org.fshot.FShot.metainfo.xml`, `assets/icons/generate_hicolor_icons.py`, `packaging/linux/icons/hicolor/*` (9 size), `packaging/linux/appimage/build-appimage.sh`, `src/FShot.UI/Program.fs` (`.With(Avalonia.X11PlatformOptions(WmClass = "org.fshot.FShot"))` gác `#if LINUX`).

---

## 2. Kết quả build & test (đã chạy thật session này)

- **Build (Release):** `~/.dotnet/dotnet build FShot.Linux.slnf --no-restore -c Release -v m -m:1 -nodeReuse:false` → **Build succeeded, 0 error** (warning `NU1900`/`FS0988` pre-existing/benign).
  - ⚠️ **Build Debug bị lỗi sẵn có** (KHÔNG liên quan task này): `Program.fs(75,14)` `WithDeveloperTools` — `AvaloniaUI.DiagnosticsSupport` 2.2.3 không expose member này trên Avalonia 12.1.2 (2 lỗi `FS0072` ở 87/106 là lan truyền từ lỗi đầu). Packaging chỉ dùng **Release**, nên không chặn.
- **Build `.deb`:** `./packaging/linux/deb/build-deb.sh amd64` → `fshot_1.0.0_amd64.deb` (**35.7 MB**). `dpkg-deb --info`/`--contents` xác nhận: binary `/usr/lib/fshot/fshot` 0755, symlink `/usr/bin/fshot`, `.desktop`/metainfo/icon `root:root` đúng quyền.
- **Verify `--version`:** publish binary `./packaging/linux/deb/.build/publish/FShot.UI --version` → **`FShot 1.0.0`**.
- **Test:** `~/.dotnet/dotnet test tests/FShot.Platform.Linux.Tests/... --no-restore -c Release -m:1 -nodeReuse:false` → **60 passed / 1 fail**.
  - ⚠️ 1 fail **sẵn có** (KHÔNG liên quan PL3.04): `LinuxStartupTests.AppImage dùng $APPIMAGE và escape khoảng trắng`.
  - ⚠️ Trong sandbox, 2 test `UnixSocketSingleInstanceTests` fail `Permission denied` (seccomp chặn `AddressFamily.Unix`). Chạy `unsandboxed: true` → không fail. Hạn chế môi trường, KHÔNG phải lỗi code.

---

## 3. VẤN ĐỀ CÒN TỒN ĐỌNG (cần xử lý ở session sau)

### 3.1 ⚠️ AppId `org.fshot.FShot` ≠ domain đã xác minh trên Flathub
- Tài khoản GitHub là `thatislg` (remote `https://github.com/thatislg/FShot.git`).
- Flathub yêu cầu AppId khớp domain đã xác minh → cần `io.github.thatislg.FShot` khi nộp thật.
- **Quyết định user:** "AppID cuối cùng là lưu file deb trên Github và tải về dùng mỗi lần sau khi deploy qua CI/CD" → **KHÔNG đổi AppId ngay**; giữ `org.fshot.FShot` cho nhất quán code/D-Bus/test, ưu tiên pipeline CI/CD build `.deb` lưu GitHub Releases. **Chỉ bắt buộc quyết định AppId nộp Flathub trước PL3.07.**

### 3.2 ⚠️ Wayland `app_id` chưa đồng bộ
- Avalonia 12.1.2 không có backend `Avalonia.Wayland` trong dependency (chỉ `Avalonia.X11`).
- `X11PlatformOptions.WmClass` đã set, nhưng Wayland `app_id` do Avalonia tự đặt theo assembly. Đồng bộ sau khi thêm backend Wayland.

### 3.3 ⬜ Chưa verify `sudo apt install` `.deb` (cần máy thật / CI)
- Môi trường sandbox cần mật khẩu sudo (`sudo -n` fail) nên chưa cài/kiểm tra icon trong Launcher/gõ `fshot --version`/`sudo apt remove`. Làm ở PL3.05 (CI) hoặc máy thật.

### 3.4 ⬜ Verify AppImage FUSE/autostart trên máy sạch (chưa làm)
- (a) FShotLog không lỗi read-only trên FUSE mount, (b) autostart `.desktop` trỏ đúng `.AppImage` gốc.

---

## 4. MỤC TIÊU TIẾP THEO (đã chốt với user)

> **User chốt:** "Mục tiêu sẽ là build deb qua CI/CD tải deb về máy cài."
> **PL3.04 đã xong** — ưu tiên kế tiếp **PL3.05 (GitHub Actions)** để pipeline CI tự build `.deb` lưu GitHub Releases, tải về máy cài qua `apt`.

### Thứ tự ưu tiên (session sau)
1. **PL3.05** — `.github/workflows/`: job `ubuntu-latest` (`xvfb-run -a dotnet test FShot.Linux.slnf -c Release`), job `windows-latest` regression, và workflow Release gắn tag `v*` xuất artifact `.deb`/`.AppImage`/`.tar.gz` (đây là chỗ "tải deb về máy").
2. **PL3.06** — Flatpak manifest + `nuget-sources.json`.
3. **PL3.07** — `flatpak-builder-lint` + nộp Flathub (chờ quyết định AppId ở 3.1).

---

## 5. Môi trường build (dùng lại y nguyên — đừng phá)

- **SDK:** `~/.dotnet/dotnet` (8.0.428, đặt theo `global.json` 8.0.425 rollForward). System `dotnet` 10.0.116 **KHÔNG dùng**.
- **Build:** `~/.dotnet/dotnet build FShot.Linux.slnf --no-restore -c Release -v m -m:1 -nodeReuse:false` (`-m:1`/`-nodeReuse:false` bắt buộc).
- **Publish (AppImage/deb):** `~/.dotnet/dotnet publish src/FShot.UI/FShot.UI.fsproj -f net8.0 -c Release -r linux-x64 --self-contained true`.
- **Test Linux:** `~/.dotnet/dotnet test tests/FShot.Platform.Linux.Tests/FShot.Platform.Linux.Tests.fsproj --no-restore -c Release -m:1 -nodeReuse:false` (cần `unsandboxed: true` để 2 test Unix socket không fail `Permission denied`).
- **Terminal hạn chế:** KHÔNG dùng shell substitution (`$VAR`, `$(...)`, backticks, `<(...)`, pipe to `head`/`tail`). Dùng `head_lines`/`tail_lines` hoặc resolve giá trị thủ công.
- **Tool có sẵn:** `dpkg-deb`, `appstreamcli`, `desktop-file-validate`, `flatpak`, `flatpak-builder`, `wget`, `curl`, `appimagetool` (đã tải vào `packaging/linux/appimage/.build/`).
- **Tool MISSING:** `lintian` (deb lint), `appimagetool` global (dùng bản local trong `.build/`).

---

## 6. Quy ước / kiến thức đã chốt (reuse, đừng đoán)

- **AppId = `org.fshot.FShot`** dùng nhất quán ở: `FShotDbusService.fs` (busName `org.fshot.FShot`, objectPath `/org/fshot/FShot`), `LinuxStartupService.fs` (`appId`), `LinuxNotificationService.fs` (`app_icon`), nhiều test.
- **Avalonia API:** `Avalonia.X11PlatformOptions(WmClass = ...)` (KHÔNG phải `Avalonia.X11.X11PlatformOptions`).
- **Binary name:** publish ra `FShot.UI` (fsproj KHÔNG đặt `<AssemblyName>`), script đổi thành `fshot` (đúng `Exec=fshot`).
- **Version:** `<Version>` trong `FShot.UI.fsproj` = `1.0.0`; `--version` giờ đọc từ `Assembly.GetEntryAssembly().GetName().Version` (đã đồng bộ PL3.04). Script đọc version từ `grep -oP '(?<=<Version>)[^<]+'`.
- **Native deps .deb:** `libX11.so.6`/`libXrandr.so.2`/`libXext.so.6`/`libc` (P/Invoke động, chỉ nạp khi X11) → ánh xạ `libx11-6`/`libxrandr2`/`libxext6`/`libc6`.
- **Tmds.DBus.Protocol 0.94.1:** xem resume Phase2 `03_09_SubPhase2_Resume_State.md` mục 5.
- **Icon:** giữ bộ hicolor riêng cho Linux (sinh từ `FShot-AppIcon-1024.png`), KHÔNG đụng bộ MSIX `FShot.Packaging/Images/`.

---

## 7. Git state (khi kết thúc session này)

- Chưa commit.
- File cần commit: `packaging/linux/deb/build-deb.sh`, `src/FShot.UI/Cli/CliArguments.fs`, `docs/3.Progress/phaseLinux/03_00_*.md`, `docs/3.Progress/phaseLinux/03_30_*.md`, + Resume này.
- Không commit: `packaging/linux/deb/*.deb`, `packaging/linux/deb/.build/`, `packaging/linux/appimage/*.AppImage`, `packaging/linux/appimage/.build/` (đã ignore trong `.gitignore`).
