#!/usr/bin/env bash
# =============================================================================
# F-Shot — macOS .app bundle build script (PM4.02)
#
# Assembles a self-contained FShot.app for osx-arm64 or osx-x64:
#   1. Compiles libfshot_macos.dylib for the target architecture
#   2. Runs `dotnet publish` self-contained for FShot.UI (net8.0)
#   3. Assembles FShot.app/Contents/{Info.plist, MacOS/, Resources/}
#
# Output:  packaging/macos/out/FShot.app (override with OUT_DIR=...)
#
# Usage:
#   ./packaging/macos/build-app.sh [osx-arm64|osx-x64] [version]
#
# Environment overrides:
#   DOTNET         Path to dotnet executable (defaults to ~/.dotnet/dotnet or PATH)
#   OUT_DIR        Output directory for FShot.app (default: packaging/macos/out)
#   BUILD_VERSION  CFBundleVersion override (default: same as version)
#   SKIP_RESTORE   Set to 1 to pass --no-restore to dotnet publish
#   SKIP_SHIM      Set to 1 to reuse existing libfshot_macos.dylib
# =============================================================================
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
PROJECT_ROOT="$(cd "$SCRIPT_DIR/../.." && pwd)"
UI_PROJECT="$PROJECT_ROOT/src/FShot.UI/FShot.UI.fsproj"
SHIM_DIR="$PROJECT_ROOT/src/FShot.Platform.MacOS/native"
SHIM_BUILD_SCRIPT="$SHIM_DIR/build-shim.sh"
SHIM_DYLIB="$SHIM_DIR/libfshot_macos.dylib"
PLIST_TEMPLATE="$SCRIPT_DIR/Info.plist.template"
ICON_SRC="$SCRIPT_DIR/assets/AppIcon.icns"
MENUBAR_ICONS_DIR="$SCRIPT_DIR/icons"

# Locate dotnet
if [[ -n "${DOTNET:-}" ]]; then
  DOTNET_BIN="$DOTNET"
elif [[ -x "$HOME/.dotnet/dotnet" ]]; then
  DOTNET_BIN="$HOME/.dotnet/dotnet"
else
  DOTNET_BIN="$(command -v dotnet)"
fi

# Resolve target RID & shim architecture
HOST_ARCH="$(uname -m)"
if [[ "$HOST_ARCH" == "arm64" ]]; then
  DEFAULT_RID="osx-arm64"
else
  DEFAULT_RID="osx-x64"
fi

RAW_ARCH="${1:-$DEFAULT_RID}"
case "$RAW_ARCH" in
  osx-arm64|arm64)
    RID="osx-arm64"
    SHIM_ARCH="arm64"
    ;;
  osx-x64|x64|x86_64)
    RID="osx-x64"
    SHIM_ARCH="x86_64"
    ;;
  *)
    echo "Unsupported architecture/RID: $RAW_ARCH (use osx-arm64 or osx-x64)" >&2
    exit 1
    ;;
esac

# Resolve version (argument > <Version> in FShot.UI.fsproj > 1.0.0)
if [[ -n "${2:-}" ]]; then
  VERSION="$2"
else
  VERSION="$(sed -n 's/.*<Version>\([^<]*\)<\/Version>.*/\1/p' "$UI_PROJECT" | head -n1)"
  if [[ -z "$VERSION" ]]; then
    VERSION="1.0.0"
  fi
fi
BUILD_VERSION="${BUILD_VERSION:-$VERSION}"

OUT_DIR="${OUT_DIR:-$SCRIPT_DIR/out}"
PUBLISH_DIR="$OUT_DIR/.publish-$RID"
APP_DIR="$OUT_DIR/FShot.app"
CONTENTS_DIR="$APP_DIR/Contents"
MACOS_DIR="$CONTENTS_DIR/MacOS"
RESOURCES_DIR="$CONTENTS_DIR/Resources"

echo "==> F-Shot macOS .app: version=$VERSION (build=$BUILD_VERSION) rid=$RID shim=$SHIM_ARCH"
echo "    dotnet:  $DOTNET_BIN"
echo "    output:  $APP_DIR"

# --- Step 1: Compile native shim ---------------------------------------------
if [[ "${SKIP_SHIM:-0}" == "1" ]]; then
  echo "==> [1/4] Skipping native shim build (SKIP_SHIM=1)"
else
  echo "==> [1/4] Building libfshot_macos.dylib ($SHIM_ARCH)"
  bash "$SHIM_BUILD_SCRIPT" "$SHIM_ARCH"
fi

if [[ ! -f "$SHIM_DYLIB" ]]; then
  echo "ERROR: Missing native shim at $SHIM_DYLIB" >&2
  exit 1
fi

# --- Step 2: dotnet publish self-contained -----------------------------------
echo "==> [2/4] Publishing FShot.UI ($RID, Release, self-contained)"
rm -rf "$PUBLISH_DIR"
mkdir -p "$PUBLISH_DIR"

PUBLISH_ARGS=(
  "$UI_PROJECT"
  -f net8.0
  -c Release
  -r "$RID"
  --self-contained true
  -p:PublishDir="$PUBLISH_DIR/"
  -v m
)
if [[ "${SKIP_RESTORE:-0}" == "1" ]]; then
  PUBLISH_ARGS+=(--no-restore)
fi

"$DOTNET_BIN" publish "${PUBLISH_ARGS[@]}"

if [[ ! -f "$PUBLISH_DIR/FShot.UI" ]]; then
  echo "ERROR: Expected published binary not found at $PUBLISH_DIR/FShot.UI" >&2
  exit 1
fi

# --- Step 3: Assemble FShot.app bundle ---------------------------------------
echo "==> [3/4] Assembling $APP_DIR"
rm -rf "$APP_DIR"
mkdir -p "$MACOS_DIR" "$RESOURCES_DIR"

# Copy published output into Contents/MacOS/ and strip debug symbols / XML docs
cp -a "$PUBLISH_DIR/." "$MACOS_DIR/"
rm -f "$MACOS_DIR"/*.pdb "$MACOS_DIR"/*.xml

# Ensure arch-matched native shim is placed in Contents/MacOS/
cp -f "$SHIM_DYLIB" "$MACOS_DIR/libfshot_macos.dylib"

# Copy AppIcon.icns and menu bar template icons into Contents/Resources/
cp -f "$ICON_SRC" "$RESOURCES_DIR/AppIcon.icns"
if [[ -d "$MENUBAR_ICONS_DIR" ]]; then
  cp -a "$MENUBAR_ICONS_DIR/." "$RESOURCES_DIR/"
fi

# Render Info.plist from template
sed \
  -e "s|{{VERSION}}|$VERSION|g" \
  -e "s|{{BUILD_VERSION}}|$BUILD_VERSION|g" \
  "$PLIST_TEMPLATE" > "$CONTENTS_DIR/Info.plist"

# --- Step 4: Permissions & validation ----------------------------------------
echo "==> [4/4] Setting permissions & validating bundle"
chmod 0755 "$MACOS_DIR/FShot.UI"
chmod 0644 "$CONTENTS_DIR/Info.plist"
chmod 0644 "$RESOURCES_DIR/AppIcon.icns"
plutil -lint "$CONTENTS_DIR/Info.plist"

# Clean up staging publish directory
rm -rf "$PUBLISH_DIR"

echo "==> Done: $APP_DIR"
echo "    Binary:  $MACOS_DIR/FShot.UI"
echo "    Verify:  \"$MACOS_DIR/FShot.UI\" --version"
echo "    Launch:  open \"$APP_DIR\""
