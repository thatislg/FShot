# F-Shot Linux Progress — Sub-Phase 3: Quy trình Đóng gói (AppImage, `.deb`, Flatpak) & Phát hành Flathub Store

- **Milestone:** `P2.M06` (Packaging, Multi-OS CI/CD & Flathub Release)
- **Trạng thái:** IN PROGRESS (5 / 7 tasks; PL3.06/PL3.07 Flatpak & Flathub tạm hoãn theo quyết định — chỉ phát hành AppImage + `.deb` qua CI)
- **File tổng quan:** [03_00_Linux_Progress_Overview.md](file:///home/lmo1720/LMO-LAB/FShot/docs/3.Progress/phaseLinux/03_00_Linux_Progress_Overview.md)
- **Công cụ chính:** `dotnet publish`, `appimagetool`, `dpkg-deb`, `appstreamcli`, `flatpak-builder` & `flatpak-builder-lint` (Flathub)
- **Tài liệu thiết kế liên quan:**
  - [07_01_DesktopAssetsAndPackaging.md](file:///home/lmo1720/LMO-LAB/FShot/docs/2.Design/Phase2/07_Linux_Packaging_And_Execution/07_01_DesktopAssetsAndPackaging.md)
  - [07_02_ExecutionPlanAndTesting.md](file:///home/lmo1720/LMO-LAB/FShot/docs/2.Design/Phase2/07_Linux_Packaging_And_Execution/07_02_ExecutionPlanAndTesting.md)

---

## 1. Tổng quan Pipeline Phân phối Đa kênh trên Linux

Tương tự như `FShot.Packaging` xuất `.msixupload` lên Windows Store và bản `.zip` portable trên Windows, F-Shot trên Linux hướng tới **3 kênh phân phối chuẩn**:

```mermaid
flowchart LR
    Src["FShot.UI (.fsproj)\nnet8.0 Linux"] --> Pub["dotnet publish\nlinux-x64 & linux-arm64"]
    Pub --> AppImg["Kênh 1: AppImage\n(1 file chạy ngay không cài đặt)"]
    Pub --> Deb["Kênh 2: Gói .deb\n(apt install cho Ubuntu/Debian/Mint)"]
    Src --> Flatpak["Kênh 3: Flatpak Builder\n(org.freedesktop.Sdk.Extension.dotnet8)"]
    Flatpak --> Flathub["Flathub Store\n(Kênh Store chính trên mọi Distro Linux)"]
```

---

## 2. Quy trình Tổng quan 7 Bước (`PL3.01` → `PL3.07`)

| Bước | Mã Task | Giai đoạn | Kết quả đầu ra (Deliverable) |
| :---: | :---: | :--- | :--- |
| **Step 1** | `PL3.01` | **Định danh AppID, Icons & Window Class** | Chuẩn hóa Reverse-DNS AppID, icon `hicolor` đa kích cỡ và `WmClass` trong Avalonia. |
| **Step 2** | `PL3.02` | **Desktop Entry & AppStream MetaInfo** | File `<AppId>.desktop` (có Quick Actions) và `<AppId>.metainfo.xml` pass `appstreamcli validate`. |
| **Step 3** | `PL3.03` | **Đóng gói Bản Portable AppImage** | Script `build-appimage.sh` xuất `FShot-<ver>-x86_64.AppImage` & `aarch64.AppImage`. |
| **Step 4** | `PL3.04` | **Đóng gói `.deb` cho Hệ Debian/Ubuntu** | Script `build-deb.sh` xuất `fshot_<ver>_amd64.deb` & `arm64.deb` cài sạch qua `apt`. |
| **Step 5** | `PL3.05` | **Thiết lập GitHub Actions Multi-OS CI/CD** | Workflow tự động chạy `dotnet test` + `xvfb-run` trên Linux và regression build trên Windows. |
| **Step 6** | `PL3.06` | **Đóng gói & Kiểm thử Flatpak Sandbox** | Manifest `<AppId>.yml` + `nuget-sources.json` build offline, chạy mượt trong sandbox tối thiểu. |
| **Step 7** | `PL3.07` | **Kiểm định Linter & Nộp lên Flathub Store** | Pass 100% `flatpak-builder-lint` (tương đương WACK trên Windows) & gửi PR lên `flathub/flathub`. |

---

## 3. Checklist Chi tiết Từng Bước (Actionable Progress)

### Epic L8: FreeDesktop Integration Assets

- [x] **PL3.01** Thiết lập định danh Reverse-DNS AppID, đồng bộ `WmClass` / Wayland `app_id` và bộ icon `hicolor`.
  - [x] Chốt định danh Reverse-DNS chính thức `<AppId>` = `org.fshot.FShot` (nhất quán với D-Bus bus name / autostart / notification / test hiện có).
  - [x] Cập nhật `Program.buildAvaloniaApp()` trong [Program.fs](file:///home/lmo1720/LMO-LAB/FShot/src/FShot.UI/Program.fs): `With(Avalonia.X11PlatformOptions(WmClass = "org.fshot.FShot"))` (gác `#if LINUX`) — build ✅ 0 error. Wayland `app_id` để Avalonia tự đặt theo assembly (backend Avalonia.Wayland chưa trong dependency); ghi chú đồng bộ sau khi thêm backend.
  - [x] Tạo script [generate_hicolor_icons.py](file:///home/lmo1720/LMO-LAB/FShot/assets/icons/generate_hicolor_icons.py) xuất bộ icon chuẩn `hicolor` (`16/24/32/48/64/96/128/256/512` px) vào `packaging/linux/icons/hicolor/<size>x<size>/apps/org.fshot.FShot.png`.

- [x] **PL3.02** Biên soạn `<AppId>.desktop` và `<AppId>.metainfo.xml` đa ngôn ngữ (`packaging/linux/desktop/`).
  - [x] Tạo `packaging/linux/desktop/org.fshot.FShot.desktop`:
    - [x] Khai báo `Categories=Graphics;Utility;`, `Keywords=...`, `StartupWMClass=org.fshot.FShot`, `DBusActivatable=false`.
    - [x] Khai báo 3 `[Desktop Action]` `CaptureGui` (`fshot gui`), `CaptureFull` (`fshot full -c`), `OpenConfig` (`fshot config`) kèm bản dịch `[vi]`/`[ja]`.
    - [x] `desktop-file-validate` → 0 lỗi (1 hint vô hại: 2 main category).
  - [x] Tạo `packaging/linux/desktop/org.fshot.FShot.metainfo.xml` (AppStream đa ngôn ngữ en-US/vi/ja).
    - [x] Chuyển thể mô tả/tính năng/từ khóa từ `store/listing/`; khai báo `<launchable type="desktop-id">`, `<content_rating type="oars-1.1" />`, `<developer id="org.fshot">`, `<project_license>MIT</project_license>`, `<releases>`.
    - [x] `appstreamcli validate --pedantic` → **Validation was successful** (1 warning `cid-contains-uppercase-letter` do `F` hoa — vô hại với reverse-DNS `org.fshot`).

---

### Epic L9: AppImage, `.deb` Packaging & Multi-OS CI/CD

- [x] **PL3.03** Xây dựng pipeline đóng gói bản Portable **AppImage** (`packaging/linux/appimage/`).
  - [x] Viết script [build-appimage.sh](file:///home/lmo1720/LMO-LAB/FShot/packaging/linux/appimage/build-appimage.sh):
    - [x] Chạy `dotnet publish src/FShot.UI/FShot.UI.fsproj -f net8.0 -c Release -r linux-x64 --self-contained true` (hỗ trợ tham số kiến trúc `x86_64` / `aarch64` → `linux-x64` / `linux-arm64`).
    - [x] Dựng cấu trúc `AppDir/` chuẩn (`AppRun`, `<AppId>.desktop` ở gốc AppDir + `usr/share/applications/`, `usr/bin/fshot`, `usr/share/icons/hicolor/...`, `usr/share/metainfo/<AppId>.metainfo.xml` + bản legacy `.appdata.xml` để appimagetool nhận diện).
    - [x] Giữ lại `libSkiaSharp.so` và `libHarfBuzzSharp.so` (publish self-contained trải đúng vào `runtimes/linux-x64/native/`), không nhúng `libX11`/`libfontconfig`/`libfreetype` hệ thống (nằm ngoài publish output).
    - [x] Đóng gói ra `FShot-1.0.0-x86_64.AppImage` (43 MB, squashfs) — appimagetool continuous tự tải nếu chưa có.
  - [x] **Verify runtime AppImage:** Cấp `chmod +x`, chạy trực tiếp `.AppImage` → `--version` in `FShot 0.1.0` (chuỗi hardcode trong `CliArguments.fs` — khác `<Version>1.0.0</Version>` trong fsproj; ghi nhận lệch version, chưa sửa trong task này). AppStream metadata được appimagetool validate → `Validation was successful`.
  - [ ] (Chưa kiểm thử đầy đủ trên máy không có .NET 8 SDK — môi trường hiện tại có SDK; FUSE mount read-only log và autostart AppImage sẽ verify khi có môi trường sạch.)

- [x] **PL3.04** Xây dựng pipeline đóng gói **`.deb`** cho Ubuntu / Debian / Linux Mint (`packaging/linux/deb/`).
  - [x] Viết script `packaging/linux/deb/build-deb.sh`:
    - [x] Đóng gói bản publish self-contained vào `/usr/lib/fshot/` kèm symlink `/usr/bin/fshot -> ../lib/fshot/fshot`, cài `.desktop` vào `/usr/share/applications/`, icon vào `/usr/share/icons/hicolor/` và metainfo vào `/usr/share/metainfo/`.
    - [x] Tạo `DEBIAN/control` với `Architecture: amd64` (hoặc `arm64`), `Depends: libc6, libfontconfig1, libx11-6, libxext6, libxrandr2`, và `Recommends: xdg-desktop-portal, wl-clipboard | xclip, libayatana-appindicator3-1 | libappindicator3-1`.
    - [x] Đặt đúng quyền thư mục `0755` và file cấu hình metadata `0644`; dùng `dpkg-deb --root-owner-group` ép mọi file về `root:root` bất kể uid người build (CI non-root hay local đều ra gói cài đúng quyền).
  - [x] **Verify cấu trúc `.deb`:** `dpkg-deb --info` và `--contents` xác nhận `fshot_1.0.0_amd64.deb` (35.7 MB) có đủ binary 0755, symlink `/usr/bin/fshot`, `.desktop`/metainfo/icon root:root đúng quyền; binary self-contained chạy `--version` → `FShot 1.0.0`.
  - [x] **Đồng bộ `--version` (quyết định Resume 2.1):** Thay chuỗi hardcode `printfn "FShot 0.1.0"` trong `CliArguments.fs` bằng `displayVersion()` đọc từ `Assembly.GetEntryAssembly().GetName().Version` — giờ `--version` in đúng `FShot 1.0.0` khớp `<Version>1.0.0</Version>` trong fsproj.
  - [ ] (Chưa verify `sudo apt install` + icon trong Launcher + `sudo apt remove` vì môi trường sandbox cần mật khẩu sudo — sẽ làm trên máy thật / CI ở PL3.05.)

- [x] **PL3.05** Thiết lập GitHub Actions CI/CD cho Linux (`.github/workflows/`).
  - [x] Tạo [ci.yml](file:///home/lmo1720/LMO-LAB/FShot/.github/workflows/ci.yml) kiểm thử tự động trên mỗi Push / Pull Request (nhánh `main`):
    - [x] **Job Linux (`ubuntu-latest`):** `actions/setup-dotnet` (8.0.x) + cài `xvfb` & native deps, chạy `xvfb-run -a dotnet test FShot.Linux.slnf -c Release` → **509 test XANH** (Core 263, Skia 22, UI 163, Linux 61).
    - [x] *Job Windows regression bỏ qua theo quyết định (không cần duy trì kênh Windows trong CI).*
  - [x] Tạo [release.yml](file:///home/lmo1720/LMO-LAB/FShot/.github/workflows/release.yml) tự đóng gói: `AppImage` (`x86_64`/`aarch64`), `.deb` (`amd64`/`arm64`) và tarball portable `.tar.gz`, đính kèm GitHub Release qua `softprops/action-gh-release`.
    - [x] Trigger: push lên `main` + tag `v*` + `workflow_dispatch`; chỉ tạo GitHub Release khi có tag `v*`.
    - [x] aarch64 AppImage dùng QEMU (`qemu-user-static`) để chạy `appimagetool` bản arm64; `.deb` arm64 build trực tiếp (dpkg-deb độc lập kiến trúc).
  - [x] **Sửa test flaky kèm theo:** `LinuxStartupTests`/`SessionDetectorTests`/`LinuxPlatformPathsTests` ghi biến môi trường toàn cục gây race khi xunit chạy song song → thêm [AssemblyInfo.fs](file:///home/lmo1720/LMO-LAB/FShot/tests/FShot.Platform.Linux.Tests/AssemblyInfo.fs) với `[<assembly: CollectionBehavior(DisableTestParallelization = true)>]`.

---

### Epic L10: Flatpak Sandbox & Phát hành Chính thức lên Flathub Store

> **TẠM HOÃN** — Quyết định: không theo đuổi kênh Flatpak/Flathub; chỉ phát hành AppImage + `.deb` qua GitHub Actions (PL3.05). Hai task PL3.06/PL3.07 giữ nguyên trạng thái pending, có thể kích hoạt lại sau nếu cần.

- [ ] **PL3.06** Đóng gói **Flatpak** và kiểm thử quyền Sandbox tối thiểu (`packaging/linux/flatpak/`).
  - [ ] Tạo script sinh file nguồn NuGet ngoại tuyến `nuget-sources.json` (vì môi trường build chính thức của Flathub cắt hoàn toàn kết nối Internet trong bước compile để đảm bảo reproducible build!).
  - [ ] Biên soạn manifest `packaging/linux/flatpak/<AppId>.yml`:
    - [ ] Sử dụng `runtime: org.freedesktop.Platform`, `runtime-version: '24.08'`, `sdk: org.freedesktop.Sdk`, `sdk-extensions: [org.freedesktop.Sdk.Extension.dotnet8]`.
    - [ ] Cấu hình `finish-args` tuân thủ nguyên tắc tối quyền (Least Privilege):
      - [ ] `--share=ipc`
      - [ ] `--socket=wayland` và `--socket=fallback-x11` (chỉ mở X11 khi không có Wayland!)
      - [ ] `--device=dri` (GPU acceleration cho Skia canvas)
      - [ ] `--talk-name=org.kde.StatusNotifierWatcher` (System Tray SNI)
      - [ ] `--talk-name=org.freedesktop.Notifications` & `--talk-name=org.freedesktop.FileManager1`
      - [ ] `--filesystem=xdg-pictures` (lưu nhanh vào thư mục Pictures)
  - [ ] Build và cài thử cục bộ bằng `flatpak-builder --user --install --force-clean build-dir <AppId>.yml`.
  - [ ] **Verify runtime trong Flatpak Sandbox:**
    - [ ] Chạy `flatpak run <AppId>` và `flatpak run <AppId> gui`.
    - [ ] Kiểm tra chụp màn hình qua Portal, copy clipboard, lưu nhanh vào `~/Pictures`, lưu Save As ra thư mục ngoài `~/Documents` (qua FileChooser Portal), bật autostart (qua Background Portal) và click mở file từ thông báo.

- [ ] **PL3.07** Kiểm định chất lượng Flathub Linter & Nộp hồ sơ phát hành lên **Flathub Store**.
  - [ ] Chạy bộ kiểm định chính thức của Flathub (tương đương bước chạy WACK cho Windows Store):
    - [ ] `flatpak run --command=flatpak-builder-lint org.flatpak.Builder manifest packaging/linux/flatpak/<AppId>.yml` → Pass 0 lỗi.
    - [ ] `flatpak run --command=flatpak-builder-lint org.flatpak.Builder repo repo/` → Pass 0 lỗi (kiểm tra kích thước icon, metainfo screenshots URL hợp lệ, quyền sandbox không vi phạm chính sách Flathub).
  - [ ] Chuẩn bị ghi chú thẩm định (Submission Notes) giải thích ngắn gọn lý do sử dụng `--talk-name=org.freedesktop.FileManager1` (highlight ảnh vừa lưu) và `--filesystem=xdg-pictures` (quick-save screenshot không cần hộp thoại lặp lại, tương tự quyền của Flameshot trên Flathub).
  - [ ] Mở Pull Request nộp manifest lên repository chính thức `flathub/flathub` (nhánh `new-pr`), theo dõi testbot Flathub build trên cả `x86_64` và `aarch64` cho đến khi được duyệt phát hành lên trang `https://flathub.org`.
