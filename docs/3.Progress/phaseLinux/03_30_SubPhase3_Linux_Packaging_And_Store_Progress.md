# F-Shot Linux Progress — Sub-Phase 3: Quy trình Đóng gói (AppImage, `.deb`, Flatpak) & Phát hành Flathub Store

- **Milestone:** `P2.M06` (Packaging, Multi-OS CI/CD & Flathub Release)
- **Trạng thái:** PENDING (0 / 7 tasks)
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

- [ ] **PL3.01** Thiết lập định danh Reverse-DNS AppID, đồng bộ `WmClass` / Wayland `app_id` và bộ icon `hicolor`.
  - [ ] Chốt định danh Reverse-DNS chính thức `<AppId>` (ví dụ `io.github.<username>.FShot` khớp tài khoản GitHub hoặc domain đã xác minh của dự án để đáp ứng yêu cầu xác thực chủ sở hữu của Flathub).
  - [ ] Cập nhật `Program.buildAvaloniaApp()` trong [Program.fs](file:///home/lmo1720/LMO-LAB/FShot/src/FShot.UI/Program.fs): cấu hình `X11PlatformOptions(WmClass = "<AppId>")` và thông tin ứng dụng để thanh Dock của GNOME / KDE Plasma ghép đúng cửa sổ F-Shot với biểu tượng ứng dụng (không bị hiện icon bánh răng mặc định).
  - [ ] Mở rộng script sinh icon trong [assets/icons/](file:///home/lmo1720/LMO-LAB/FShot/assets/icons) từ file gốc `FShot-AppIcon-1024.png` xuất đủ chuẩn FreeDesktop `hicolor` (`16x16`, `32x32`, `48x48`, `64x64`, `128x128`, `256x256`, `512x512` PNG + icon scalable nếu có).

- [ ] **PL3.02** Biên soạn `<AppId>.desktop` và `<AppId>.metainfo.xml` đa ngôn ngữ (`packaging/linux/desktop/`).
  - [ ] Tạo `packaging/linux/desktop/<AppId>.desktop`:
    - [ ] Khai báo `Categories=Graphics;Utility;`, `Keywords=screenshot;capture;annotation;flameshot;`, `StartupWMClass=<AppId>`, `DBusActivatable=false`.
    - [ ] Khai báo 3 `[Desktop Action]` khi nhấp chuột phải vào icon trên Dock/Menu: `CaptureGui` (`fshot gui`), `CaptureFull` (`fshot full -c`), `OpenConfig` (`fshot config`) với bản dịch tên hành động tiếng Việt (`[vi]`), Anh, Nhật (`[ja]`).
    - [ ] Kiểm tra cú pháp bằng lệnh `desktop-file-validate <AppId>.desktop` đạt 0 lỗi, 0 cảnh báo.
  - [ ] Tạo `packaging/linux/desktop/<AppId>.metainfo.xml` (chuẩn AppStream cho Flathub / GNOME Software / KDE Discover):
    - [ ] Chuyển thể nội dung mô tả, tính năng, từ khóa và ảnh chụp màn hình đa ngôn ngữ (`en-US`, `vi`, `ja`) có sẵn từ [store/listing/](file:///home/lmo1720/LMO-LAB/FShot/store/listing) và [store/screenshots/](file:///home/lmo1720/LMO-LAB/FShot/store/screenshots).
    - [ ] Khai báo `<launchable type="desktop-id"><AppId>.desktop</launchable>`, `<content_rating type="oars-1.1" />`, `<developer id="...">`, giấy phép `<project_license>` khớp `LICENSE`, và thẻ `<releases>`.
    - [ ] Kiểm tra nghiêm ngặt bằng lệnh `appstreamcli validate --pedantic <AppId>.metainfo.xml` đạt `Validation was successful`.

---

### Epic L9: AppImage, `.deb` Packaging & Multi-OS CI/CD

- [ ] **PL3.03** Xây dựng pipeline đóng gói bản Portable **AppImage** (`packaging/linux/appimage/`).
  - [ ] Viết script `packaging/linux/appimage/build-appimage.sh`:
    - [ ] Chạy `dotnet publish src/FShot.UI/FShot.UI.fsproj -f net8.0 -c Release -r linux-x64 --self-contained true` (và hỗ trợ tham số kiến trúc `linux-arm64`).
    - [ ] Dựng cấu trúc `AppDir/` chuẩn (`AppRun`, `<AppId>.desktop`, `usr/bin/fshot`, `usr/share/icons/hicolor/...`, `usr/share/metainfo/<AppId>.metainfo.xml`).
    - [ ] Giữ lại `libSkiaSharp.so` và `libHarfBuzzSharp.so` đi kèm, tuyệt đối không bó cứng các thư viện hệ thống nằm trong AppImage excludelist (`libc`, `libX11`, `libwayland-client`, `libfontconfig`, `libfreetype`).
    - [ ] Đóng gói ra file `FShot-<version>-x86_64.AppImage`.
  - [ ] **Verify runtime AppImage:** Cấp quyền `chmod +x`, chạy trực tiếp file `.AppImage` trên máy không cài `.NET 8 SDK`:
    - [ ] Xác nhận `FShotLog` không bị lỗi read-only trên mount FUSE `/tmp/.mount_FShotXXXX`.
    - [ ] Bật "Khởi động cùng hệ thống" trong `SettingsWindow`, kiểm tra file `~/.config/autostart/<AppId>.desktop` trỏ chính xác vào đường dẫn file `.AppImage` gốc của người dùng.

- [ ] **PL3.04** Xây dựng pipeline đóng gói **`.deb`** cho Ubuntu / Debian / Linux Mint (`packaging/linux/deb/`).
  - [ ] Viết script `packaging/linux/deb/build-deb.sh`:
    - [ ] Đóng gói bản publish self-contained vào `/usr/lib/fshot/` kèm symlink `/usr/bin/fshot`, cài `.desktop` vào `/usr/share/applications/`, icon vào `/usr/share/icons/hicolor/` và metainfo vào `/usr/share/metainfo/`.
    - [ ] Tạo `DEBIAN/control` với `Architecture: amd64` (hoặc `arm64`), `Depends: libc6, libfontconfig1, libx11-6, libxext6, libxrandr2`, và `Recommends: xdg-desktop-portal, wl-clipboard | xclip, libayatana-appindicator3-1 | libappindicator3-1`.
    - [ ] Đặt đúng quyền thư mục `0755` và file cấu hình metadata `0644` để `lintian` không báo lỗi quyền sở hữu.
  - [ ] **Verify runtime `.deb`:** Cài thử bằng `sudo apt install ./fshot_<version>_amd64.deb`, kiểm tra icon xuất hiện ngay trong Application Launcher, gõ `fshot --version` và `fshot gui` từ terminal bất kỳ, sau đó gỡ sạch bằng `sudo apt remove fshot`.

- [ ] **PL3.05** Thiết lập GitHub Actions Multi-OS CI/CD (`.github/workflows/`).
  - [ ] Tạo workflow kiểm thử tự động trên mỗi Push / Pull Request:
    - [ ] **Job Linux (`ubuntu-latest`):** Cài `xvfb`, chạy `xvfb-run -a dotnet test FShot.Linux.slnf -c Release` để kiểm thử toàn bộ Core, Skia, UI Headless và X11/IPC integration tests.
    - [ ] **Job Windows Regression (`windows-latest`):** Chạy `dotnet build FShot.sln -c Release` và `dotnet test` trên Windows để đảm bảo mọi thay đổi ở `Core` / `Common` / `UI` không bao giờ làm gãy bản Windows Store.
  - [ ] Tạo workflow Release tự động xuất bộ artifacts: `AppImage` (`x86_64`, `aarch64`), `.deb` (`amd64`, `arm64`) và tarball `.tar.gz` khi gắn tag phiên bản `v*`.

---

### Epic L10: Flatpak Sandbox & Phát hành Chính thức lên Flathub Store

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
