#!/usr/bin/env bash
# =============================================================================
# F-Shot — macOS .dmg installer build script (PM4.03)
#
# Creates a compressed drag-and-drop .dmg containing FShot.app and a symlink
# to /Applications.
#
# Output:  packaging/macos/out/FShot-<version>-<arch>.dmg
#          (NOT in .gitignore so GitHub Actions upload-artifact picks it up)
#
# Usage:
#   ./packaging/macos/build-dmg.sh [osx-arm64|osx-x64] [version]
#
# Environment overrides:
#   APP_DIR   Path to FShot.app (default: packaging/macos/out/FShot.app)
#   OUT_DIR   Output directory for .dmg (default: packaging/macos/out)
#   VOL_NAME  Volume name shown when mounted (default: F-Shot)
# =============================================================================
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
PROJECT_ROOT="$(cd "$SCRIPT_DIR/../.." && pwd)"
UI_PROJECT="$PROJECT_ROOT/src/FShot.UI/FShot.UI.fsproj"

# Resolve arch / RID
HOST_ARCH="$(uname -m)"
if [[ "$HOST_ARCH" == "arm64" ]]; then
  DEFAULT_ARCH="arm64"
else
  DEFAULT_ARCH="x64"
fi

RAW_ARCH="${1:-$DEFAULT_ARCH}"
case "$RAW_ARCH" in
  osx-arm64|arm64)
    ARCH="arm64"
    ;;
  osx-x64|x64|x86_64)
    ARCH="x64"
    ;;
  *)
    echo "Unsupported architecture/RID: $RAW_ARCH (use osx-arm64 or osx-x64)" >&2
    exit 1
    ;;
esac

# Resolve version
OUT_DIR="${OUT_DIR:-$SCRIPT_DIR/out}"
APP_DIR="${APP_DIR:-$OUT_DIR/FShot.app}"
VOL_NAME="${VOL_NAME:-F-Shot}"

if [[ ! -d "$APP_DIR" ]]; then
  echo "ERROR: App bundle not found at $APP_DIR" >&2
  echo "Run ./packaging/macos/build-app.sh first." >&2
  exit 1
fi

if [[ -n "${2:-}" ]]; then
  VERSION="$2"
elif [[ -f "$APP_DIR/Contents/Info.plist" ]]; then
  VERSION="$(/usr/libexec/PlistBuddy -c "Print :CFBundleShortVersionString" "$APP_DIR/Contents/Info.plist" 2>/dev/null || true)"
fi
if [[ -z "${VERSION:-}" ]]; then
  VERSION="$(sed -n 's/.*<Version>\([^<]*\)<\/Version>.*/\1/p' "$UI_PROJECT" | head -n1)"
fi
if [[ -z "${VERSION:-}" ]]; then
  VERSION="1.0.0"
fi

mkdir -p "$OUT_DIR"
DMG_NAME="FShot-${VERSION}-${ARCH}.dmg"
DMG_PATH="$OUT_DIR/$DMG_NAME"
STAGING_DIR="$OUT_DIR/.dmg-staging-${ARCH}"

echo "==> F-Shot macOS .dmg: version=$VERSION arch=$ARCH"
echo "    source:  $APP_DIR"
echo "    output:  $DMG_PATH"

cleanup() {
  rm -rf "$STAGING_DIR"
}
trap cleanup EXIT

# --- Step 1: Prepare staging folder ------------------------------------------
echo "==> [1/2] Preparing staging directory"
rm -rf "$STAGING_DIR" "$DMG_PATH"
mkdir -p "$STAGING_DIR"

cp -a "$APP_DIR" "$STAGING_DIR/FShot.app"
ln -s /Applications "$STAGING_DIR/Applications"

# --- Step 2: Create compressed UDZO .dmg via hdiutil -------------------------
echo "==> [2/2] Creating compressed DMG ($DMG_NAME)"
hdiutil create \
  -volname "$VOL_NAME" \
  -srcfolder "$STAGING_DIR" \
  -ov \
  -format UDZO \
  -imagekey zlib-level=9 \
  "$DMG_PATH"

ls -lh "$DMG_PATH"
echo "==> Done: $DMG_PATH"
echo "    Verify:  hdiutil attach \"$DMG_PATH\" -nobrowse -readonly"
