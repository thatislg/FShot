#!/usr/bin/env bash
# =============================================================================
# F-Shot — AppImage build script (PL3.03)
#
# Đóng gói bản Portable AppImage 1-file cho Linux từ `dotnet publish` self-contained.
# Output:  FShot-<version>-x86_64.AppImage  (hoặc ...-aarch64.AppImage)
#
# Usage:
#   ./build-appimage.sh [x86_64|aarch64]
#
# Yêu cầu:
#   - .NET 8 SDK (`~/.dotnet/dotnet`)
#   - `appimagetool` (tự động tải nếu chưa có, hoặc set biến APPIMAGETOOL)
# =============================================================================
set -euo pipefail

# --- Cấu hình ----------------------------------------------------------------
APP_ID="org.fshot.FShot"
PROJECT_ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../../.." && pwd)"
UI_PROJECT="$PROJECT_ROOT/src/FShot.UI/FShot.UI.fsproj"
DESKTOP_SRC="$PROJECT_ROOT/packaging/linux/desktop/$APP_ID.desktop"
METAINFO_SRC="$PROJECT_ROOT/packaging/linux/desktop/$APP_ID.metainfo.xml"
ICON_DIR="$PROJECT_ROOT/packaging/linux/icons/hicolor"
DOTNET="${DOTNET:-$HOME/.dotnet/dotnet}"

# Kiến trúc (mặc định x86_64, khớp `uname -m` nếu không truyền tham số).
ARCH="${1:-x86_64}"
case "$ARCH" in
  x86_64|amd64) RID="linux-x64";    APPIMAGE_ARCH="x86_64" ;;
  aarch64|arm64) RID="linux-arm64"; APPIMAGE_ARCH="aarch64" ;;
  *) echo "Unsupported arch: $ARCH (dùng x86_64 hoặc aarch64)" >&2; exit 1 ;;
esac

# Version: đọc từ <Version> trong fsproj để đồng bộ với metainfo <release>.
VERSION="$(grep -oP '(?<=<Version>)[^<]+' "$UI_PROJECT" | head -n1)"
if [[ -z "$VERSION" ]]; then VERSION="1.0.0"; fi

BUILD_DIR="$PROJECT_ROOT/packaging/linux/appimage/.build"
APPDIR="$BUILD_DIR/AppDir"
PUBLISH_DIR="$BUILD_DIR/publish"
OUT_FILE="$PROJECT_ROOT/packaging/linux/appimage/FShot-$VERSION-$APPIMAGE_ARCH.AppImage"

echo "==> F-Shot AppImage: version=$VERSION  arch=$ARCH (rid=$RID)"

# --- Bước 1: dotnet publish self-contained ----------------------------------
echo "==> [1/5] dotnet publish ($RID, self-contained)"
"$DOTNET" publish "$UI_PROJECT" \
  -f net8.0 \
  -c Release \
  -r "$RID" \
  --self-contained true \
  -p:PublishDir="$PUBLISH_DIR/" \
  -v m

# --- Bước 2: Dựng cấu trúc AppDir chuẩn -------------------------------------
echo "==> [2/5] Dựng AppDir"
rm -rf "$APPDIR"
mkdir -p "$APPDIR/usr/bin"
mkdir -p "$APPDIR/usr/share/icons/hicolor"
mkdir -p "$APPDIR/usr/share/metainfo"
mkdir -p "$APPDIR/usr/share/applications"

# Binary chính: đặt tại usr/bin/fshot (Exec=fshot trong .desktop).
# Tên assembly mặc định là FShot.UI (fsproj không đặt <AssemblyName>), nên nếu
# publish ra `FShot.UI` ta đổi thành `fshot`.
if [[ -f "$PUBLISH_DIR/fshot" ]]; then
  cp -a "$PUBLISH_DIR/fshot" "$APPDIR/usr/bin/fshot"
else
  cp -a "$PUBLISH_DIR/FShot.UI" "$APPDIR/usr/bin/fshot"
fi
chmod +x "$APPDIR/usr/bin/fshot"

# Toàn bộ managed DLL + native libs (libSkiaSharp.so / libHarfBuzzSharp.so nằm
# trong runtimes/linux-<arch>/native/, publish self-contained đã trải đúng chỗ).
cp -a "$PUBLISH_DIR/." "$APPDIR/usr/bin/"

# --- Bước 3: Tài sản desktop (icon, .desktop, metainfo) ----------------------
echo "==> [3/5] Tài sản desktop"
# Icon hicolor đa kích cỡ (Flathub/freedesktop yêu cầu).
cp -a "$ICON_DIR"/. "$APPDIR/usr/share/icons/hicolor/"
# Icon gốc tại AppDir (appimagetool dùng cho icon file .AppImage).
cp -a "$ICON_DIR/256x256/apps/$APP_ID.png" "$APPDIR/$APP_ID.png"
# .desktop: AppImage quy ước đặt tại gốc AppDir (và bản trong applications cho menu).
cp -a "$DESKTOP_SRC" "$APPDIR/$APP_ID.desktop"
cp -a "$DESKTOP_SRC" "$APPDIR/usr/share/applications/$APP_ID.desktop"
# MetaInfo (chuẩn hiện đại .metainfo.xml cho flatpak-builder-lint/Flathub).
cp -a "$METAINFO_SRC" "$APPDIR/usr/share/metainfo/$APP_ID.metainfo.xml"
# Bản legacy .appdata.xml để appimagetool (bản continuous 2023) nhận diện upstream metadata.
cp -a "$METAINFO_SRC" "$APPDIR/usr/share/metainfo/$APP_ID.appdata.xml"

# --- Bước 4: AppRun launcher -------------------------------------------------
echo "==> [4/5] Viết AppRun"
cat > "$APPDIR/AppRun" <<'APPRUN_EOF'
#!/usr/bin/env bash
# AppRun cho F-Shot AppImage — chạy binary self-contained trong usr/bin/fshot.
HERE="$(dirname "$(readlink -f "${BASH_SOURCE[0]}")")"
export PATH="$HERE/usr/bin:$PATH"
exec "$HERE/usr/bin/fshot" "$@"
APPRUN_EOF
chmod +x "$APPDIR/AppRun"

# --- Bước 5: appimagetool ----------------------------------------------------
echo "==> [5/5] appimagetool"
APPIMAGETOOL="${APPIMAGETOOL:-}"
if [[ -z "$APPIMAGETOOL" ]] && ! command -v appimagetool >/dev/null 2>&1; then
  APPIMAGETOOL="$BUILD_DIR/appimagetool-$APPIMAGE_ARCH.AppImage"
  if [[ ! -x "$APPIMAGETOOL" ]]; then
    echo "     Tải appimagetool..."
    wget -q "https://github.com/AppImage/AppImageKit/releases/download/continuous/appimagetool-$APPIMAGE_ARCH.AppImage" \
      -O "$APPIMAGETOOL"
    chmod +x "$APPIMAGETOOL"
  fi
elif [[ -z "$APPIMAGETOOL" ]]; then
  APPIMAGETOOL="appimagetool"
fi

echo "     Đóng gói $OUT_FILE"
# ARCH=<arch> cho appimagetool để ghi đúng magic ELF cho target kiến trúc.
ARCH="$APPIMAGE_ARCH" "$APPIMAGETOOL" "$APPDIR" "$OUT_FILE"

echo "==> Hoàn tất: $OUT_FILE"
