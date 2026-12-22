#!/usr/bin/env bash
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
SRC="$SCRIPT_DIR/fshot_macos_shim.m"
OUT="$SCRIPT_DIR/libfshot_macos.dylib"
MIN_MACOS="12.3"

MODE="${1:-host}"

COMMON_FLAGS=(
  -dynamiclib
  -fobjc-arc
  -O2
  -mmacosx-version-min="$MIN_MACOS"
  -install_name "@rpath/libfshot_macos.dylib"
  -framework Foundation
  -framework AppKit
  -framework Carbon
  -framework CoreGraphics
  -framework CoreMedia
  -framework CoreVideo
  -framework ScreenCaptureKit
  -framework ServiceManagement
  -framework UserNotifications
)

build_arch() {
  local arch="$1"
  local dest="$2"
  echo "Building libfshot_macos.dylib ($arch, min macOS $MIN_MACOS)..."
  clang "${COMMON_FLAGS[@]}" -arch "$arch" -o "$dest" "$SRC"
}

case "$MODE" in
  arm64|x86_64)
    build_arch "$MODE" "$OUT"
    ;;
  universal)
    TMP_ARM="$SCRIPT_DIR/libfshot_macos_arm64.dylib"
    TMP_X64="$SCRIPT_DIR/libfshot_macos_x86_64.dylib"
    trap 'rm -f "$TMP_ARM" "$TMP_X64"' EXIT
    build_arch arm64 "$TMP_ARM"
    build_arch x86_64 "$TMP_X64"
    lipo -create -output "$OUT" "$TMP_ARM" "$TMP_X64"
    ;;
  host)
    HOST_ARCH="$(uname -m)"
    build_arch "$HOST_ARCH" "$OUT"
    ;;
  *)
    echo "Usage: $0 [host|arm64|x86_64|universal]" >&2
    exit 1
    ;;
esac

file "$OUT"
echo "Done: $OUT"
