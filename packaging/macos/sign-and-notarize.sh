#!/usr/bin/env bash
# =============================================================================
# F-Shot — macOS code signing & notarization script (PM4.04)
#
# Performs inside-out code signing with Hardened Runtime entitlements, optional
# Apple notarization (notarytool), and offline ticket stapling (stapler).
# Also supports --ad-hoc dry-run mode for developers without an Apple Developer ID.
#
# Usage:
#   ./packaging/macos/sign-and-notarize.sh [options]
#
# Options:
#   --app <path>       Path to FShot.app (default: packaging/macos/out/FShot.app)
#   --dmg <path>       Optional path to .dmg to sign, notarize, and staple
#   --ad-hoc           Ad-hoc sign locally with identity "-" (skips timestamp & notarization)
#   --skip-notarize    Sign with Developer ID but skip notarytool & stapler
#   -h, --help         Show this help message
#
# Environment variables (Developer ID mode):
#   CODESIGN_IDENTITY   Signing identity, e.g. "Developer ID Application: Name (TEAMID)"
#   ENTITLEMENTS        Path to entitlements.plist (default: packaging/macos/entitlements.plist)
#   NOTARY_PROFILE      xcrun notarytool keychain profile name (preferred), OR set:
#   APPLE_ID            Apple ID email
#   APPLE_TEAM_ID       10-character Apple Developer Team ID
#   APPLE_APP_PASSWORD  App-specific password for notarization
# =============================================================================
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
APP_DIR="${APP_DIR:-$SCRIPT_DIR/out/FShot.app}"
DMG_PATH="${DMG_PATH:-}"
ENTITLEMENTS="${ENTITLEMENTS:-$SCRIPT_DIR/entitlements.plist}"
IDENTITY="${CODESIGN_IDENTITY:-}"
AD_HOC=0
SKIP_NOTARIZE=0

usage() {
  sed -n '2,25p' "$0" | sed 's/^# \{0,1\}//'
}

while [[ $# -gt 0 ]]; do
  case "$1" in
    --app)
      APP_DIR="$2"
      shift 2
      ;;
    --dmg)
      DMG_PATH="$2"
      shift 2
      ;;
    --ad-hoc)
      AD_HOC=1
      shift
      ;;
    --skip-notarize)
      SKIP_NOTARIZE=1
      shift
      ;;
    -h|--help)
      usage
      exit 0
      ;;
    *)
      echo "Unknown option: $1" >&2
      usage >&2
      exit 1
      ;;
  esac
done

if [[ ! -d "$APP_DIR" ]]; then
  echo "ERROR: App bundle not found: $APP_DIR" >&2
  exit 1
fi

if [[ ! -f "$ENTITLEMENTS" ]]; then
  echo "ERROR: Entitlements plist not found: $ENTITLEMENTS" >&2
  exit 1
fi

if [[ -n "$DMG_PATH" && ! -f "$DMG_PATH" ]]; then
  echo "ERROR: DMG file not found: $DMG_PATH" >&2
  exit 1
fi

if [[ "$AD_HOC" == "1" ]]; then
  IDENTITY="-"
  SKIP_NOTARIZE=1
  SIGN_FLAGS=(--force --sign "$IDENTITY" --options runtime --entitlements "$ENTITLEMENTS")
  INNER_SIGN_FLAGS=(--force --sign "$IDENTITY" --options runtime)
  DMG_SIGN_FLAGS=(--force --sign "$IDENTITY")
  echo "==> Mode: ad-hoc dry-run (identity '-', timestamp & notarization skipped)"
else
  if [[ -z "$IDENTITY" ]]; then
    echo "ERROR: CODESIGN_IDENTITY is required (or pass --ad-hoc for local dry-run)." >&2
    exit 1
  fi
  SIGN_FLAGS=(--force --sign "$IDENTITY" --options runtime --entitlements "$ENTITLEMENTS" --timestamp)
  INNER_SIGN_FLAGS=(--force --sign "$IDENTITY" --options runtime --timestamp)
  DMG_SIGN_FLAGS=(--force --sign "$IDENTITY" --timestamp)
  echo "==> Mode: Developer ID signing (identity: $IDENTITY)"
fi

# --- Step 1: Inside-out signing of inner native libraries & binaries ---------
echo "==> [1/4] Signing inner libraries and executables in $APP_DIR"
CONTENTS_MACOS="$APP_DIR/Contents/MacOS"
MAIN_BIN="$CONTENTS_MACOS/FShot.UI"

# Sign all .dylib and .so native libraries first (Mach-O)
while IFS= read -r -d '' lib; do
  echo "    codesign: ${lib#$APP_DIR/}"
  codesign "${INNER_SIGN_FLAGS[@]}" "$lib"
done < <(find "$APP_DIR/Contents" -type f \( -name "*.dylib" -o -name "*.so" \) -print0)

# Sign any auxiliary Mach-O executables inside Contents/MacOS (excluding main FShot.UI & already-signed libs)
while IFS= read -r -d '' bin; do
  if [[ "$bin" == "$MAIN_BIN" || "$bin" == *.dylib || "$bin" == *.so ]]; then
    continue
  fi
  if file "$bin" | grep -q "Mach-O"; then
    echo "    codesign (Mach-O): ${bin#$APP_DIR/}"
    codesign "${INNER_SIGN_FLAGS[@]}" "$bin"
  fi
done < <(find "$CONTENTS_MACOS" -type f -print0)

# Sign managed .dll assemblies (and any remaining metadata files like .deps.json/.runtimeconfig.json)
# in Contents/MacOS so `codesign --verify --deep --strict` passes on macOS.
EXTRA_COUNT=0
while IFS= read -r -d '' f; do
  if [[ "$f" == "$MAIN_BIN" || "$f" == *.dylib || "$f" == *.so ]]; then
    continue
  fi
  if [[ "$f" == *.dll || "$f" == *.json || "$f" == *.pdb || "$f" == *.xml ]]; then
    codesign "${INNER_SIGN_FLAGS[@]}" "$f"
    EXTRA_COUNT=$((EXTRA_COUNT + 1))
  fi
done < <(find "$CONTENTS_MACOS" -type f -print0)
echo "    codesign (managed/metadata): signed $EXTRA_COUNT files"

# Sign the main app bundle with Hardened Runtime entitlements
echo "==> [2/4] Signing app bundle: $APP_DIR"
codesign "${SIGN_FLAGS[@]}" "$APP_DIR"
codesign --verify --deep --strict --verbose=2 "$APP_DIR"

# --- Step 2: Sign DMG if provided --------------------------------------------
if [[ -n "$DMG_PATH" ]]; then
  echo "==> [3/4] Signing DMG: $DMG_PATH"
  codesign "${DMG_SIGN_FLAGS[@]}" "$DMG_PATH"
  codesign --verify --verbose=2 "$DMG_PATH"
else
  echo "==> [3/4] No DMG specified (--dmg not passed); skipping DMG signing"
fi

# --- Step 3: Notarize & staple (Developer ID mode only) ----------------------
if [[ "$SKIP_NOTARIZE" == "1" ]]; then
  echo "==> [4/4] Skipping notarization & stapling"
  echo "==> Done (signed locally)."
  exit 0
fi

if [[ -z "$DMG_PATH" ]]; then
  echo "ERROR: --dmg <path> is required for notarization and stapling." >&2
  exit 1
fi

echo "==> [4/4] Submitting $DMG_PATH for Apple notarization"
if [[ -n "${NOTARY_PROFILE:-}" ]]; then
  xcrun notarytool submit "$DMG_PATH" \
    --keychain-profile "$NOTARY_PROFILE" \
    --wait
elif [[ -n "${APPLE_ID:-}" && -n "${APPLE_TEAM_ID:-}" && -n "${APPLE_APP_PASSWORD:-}" ]]; then
  xcrun notarytool submit "$DMG_PATH" \
    --apple-id "$APPLE_ID" \
    --team-id "$APPLE_TEAM_ID" \
    --password "$APPLE_APP_PASSWORD" \
    --wait
else
  echo "ERROR: Set NOTARY_PROFILE or APPLE_ID + APPLE_TEAM_ID + APPLE_APP_PASSWORD for notarization." >&2
  exit 1
fi

echo "==> Stapling notarization ticket to $DMG_PATH"
xcrun stapler staple "$DMG_PATH"
xcrun stapler validate "$DMG_PATH"

echo "==> Done: signed, notarized, and stapled $DMG_PATH"
