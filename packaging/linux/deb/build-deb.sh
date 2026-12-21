#!/usr/bin/env bash
# =============================================================================
# F-Shot — .deb build script (PL3.04)
#
# Đóng gói bản self-contained thành gói .deb cài được qua `apt` trên
# Ubuntu / Debian / Linux Mint.
#
# Output:  fshot_<version>_amd64.deb  (hoặc ..._arm64.deb)
#
# Usage:
#   ./build-deb.sh [amd64|arm64]
#
# Yêu cầu:
#   - .NET 8 SDK (`~/.dotnet/dotnet`)
#   - `dpkg-deb` (đã có sẵn trên mọi hệ Debian/Ubuntu)
# =============================================================================
set -euo pipefail

# --- Cấu hình ----------------------------------------------------------------
APP_ID="org.fshot.FShot"
PACKAGE="fshot"
PROJECT_ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../../.." && pwd)"
UI_PROJECT="$PROJECT_ROOT/src/FShot.UI/FShot.UI.fsproj"
DESKTOP_SRC="$PROJECT_ROOT/packaging/linux/desktop/$APP_ID.desktop"
METAINFO_SRC="$PROJECT_ROOT/packaging/linux/desktop/$APP_ID.metainfo.xml"
ICON_DIR="$PROJECT_ROOT/packaging/linux/icons/hicolor"
DOTNET="${DOTNET:-$HOME/.dotnet/dotnet}"

# Kiến trúc (mặc định amd64; nhận cả x86_64/aarch64 để nhất quán với AppImage).
ARCH="${1:-amd64}"
case "$ARCH" in
  amd64|x86_64)  RID="linux-x64";    DEB_ARCH="amd64" ;;
  arm64|aarch64) RID="linux-arm64";  DEB_ARCH="arm64" ;;
  *) echo "Unsupported arch: $ARCH (dùng amd64 hoặc arm64)" >&2; exit 1 ;;
esac

# Version: đọc từ <Version> trong fsproj để đồng bộ với metainfo <release>.
VERSION="$(grep -oP '(?<=<Version>)[^<]+' "$UI_PROJECT" | head -n1)"
if [[ -z "$VERSION" ]]; then VERSION="1.0.0"; fi

BUILD_DIR="$PROJECT_ROOT/packaging/linux/deb/.build"
PKG_DIR="$BUILD_DIR/pkg"
PUBLISH_DIR="$BUILD_DIR/publish"
OUT_FILE="$PROJECT_ROOT/packaging/linux/deb/${PACKAGE}_${VERSION}_${DEB_ARCH}.deb"

echo "==> F-Shot .deb: version=$VERSION  arch=$DEB_ARCH (rid=$RID)"

# --- Bước 1: dotnet publish self-contained ----------------------------------
echo "==> [1/5] dotnet publish ($RID, self-contained)"
"$DOTNET" publish "$UI_PROJECT" \
  -f net8.0 \
  -c Release \
  -r "$RID" \
  --self-contained true \
  -p:PublishDir="$PUBLISH_DIR/" \
  -v m

# --- Bước 2: Dựng cấu trúc gói (root filesystem ảo) --------------------------
echo "==> [2/5] Dựng cây gói dpkg"
rm -rf "$PKG_DIR"
mkdir -p "$PKG_DIR/DEBIAN"
mkdir -p "$PKG_DIR/usr/lib/$PACKAGE"
mkdir -p "$PKG_DIR/usr/bin"
mkdir -p "$PKG_DIR/usr/share/applications"
mkdir -p "$PKG_DIR/usr/share/icons/hicolor"
mkdir -p "$PKG_DIR/usr/share/metainfo"

# Binary chính: đặt tại /usr/lib/fshot/fshot (self-contained, không phụ thuộc
# dotnet-runtime của distro). Tên assembly mặc định là FShot.UI (fsproj không đặt
# <AssemblyName>), nên đổi thành `fshot` (đúng `Exec=fshot` trong .desktop).
if [[ -f "$PUBLISH_DIR/fshot" ]]; then
  cp -a "$PUBLISH_DIR/fshot" "$PKG_DIR/usr/lib/$PACKAGE/fshot"
else
  cp -a "$PUBLISH_DIR/FShot.UI" "$PKG_DIR/usr/lib/$PACKAGE/fshot"
fi
chmod 0755 "$PKG_DIR/usr/lib/$PACKAGE/fshot"

# Toàn bộ managed DLL + native libs (libSkiaSharp.so / libHarfBuzzSharp.so
# nằm trong runtimes/linux-<arch>/native/, publish self-contained đã trải đúng chỗ).
cp -a "$PUBLISH_DIR/." "$PKG_DIR/usr/lib/$PACKAGE/"

# Symlink /usr/bin/fshot -> ../lib/fshot/fshot (để gõ `fshot` từ terminal bất kỳ).
ln -s "../lib/$PACKAGE/fshot" "$PKG_DIR/usr/bin/$PACKAGE"

# --- Bước 3: Tài sản desktop (icon, .desktop, metainfo) ----------------------
echo "==> [3/5] Tài sản desktop"
cp -a "$ICON_DIR"/. "$PKG_DIR/usr/share/icons/hicolor/"
cp -a "$DESKTOP_SRC" "$PKG_DIR/usr/share/applications/$APP_ID.desktop"
cp -a "$METAINFO_SRC" "$PKG_DIR/usr/share/metainfo/$APP_ID.metainfo.xml"

# --- Bước 4: DEBIAN/control ------------------------------------------------
echo "==> [4/5] Viết DEBIAN/control"
cat > "$PKG_DIR/DEBIAN/control" <<EOF
Package: $PACKAGE
Version: $VERSION
Section: graphics
Priority: optional
Architecture: $DEB_ARCH
Depends: libc6, libfontconfig1, libx11-6, libxext6, libxrandr2
Recommends: xdg-desktop-portal, wl-clipboard | xclip, libayatana-appindicator3-1 | libappindicator3-1
Maintainer: LMO-LAB <thatislg@users.noreply.github.com>
Homepage: https://github.com/thatislg/FShot
Description: Fast screenshot and annotation tool
 F-Shot is a fast, lightweight screenshot and annotation tool.
 Press PrintScreen (or your own hotkey), drag to select an area,
 annotate it right on the screen, then copy it to the clipboard
 or save it — without opening a separate editor.
 Works fully offline with no account, ads or telemetry.
EOF

# --- Bước 5: Chuẩn hóa quyền & đóng gói bằng dpkg-deb ------------------------
echo "==> [5/5] Chuẩn hóa quyền + dpkg-deb"
# Thư mục 0755, file thường 0644, binary/script 0755 — tránh lintian báo lỗi
# quyền sở hữu. Symlink /usr/bin/fshot giữ nguyên (không chmod theo target).
find "$PKG_DIR" -type d -exec chmod 0755 {} +
find "$PKG_DIR" -type f -exec chmod 0644 {} +
chmod 0755 "$PKG_DIR/usr/lib/$PACKAGE/fshot"

echo "     Đóng gói $OUT_FILE"
# --root-owner-group: ép mọi file về root:root bất kể uid của người build
# (CI chạy non-root hay local đều ra gói cài đúng quyền trên máy đích).
dpkg-deb --root-owner-group --build "$PKG_DIR" "$OUT_FILE"

echo "==> Hoàn tất: $OUT_FILE"
echo "     Kiểm tra: dpkg-deb --info $OUT_FILE"
echo "     Cài thử:  sudo apt install $OUT_FILE"
