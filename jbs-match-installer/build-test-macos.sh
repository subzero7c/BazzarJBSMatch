#!/usr/bin/env bash
set -Eeuo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
TARGET="aarch64-apple-darwin"
TEST_CONFIG="$SCRIPT_DIR/src-tauri/tauri.test-macos.conf.json"
BUNDLE_DIR="$SCRIPT_DIR/src-tauri/target/$TARGET/release/bundle/dmg"
ARTIFACT_DIR="$SCRIPT_DIR/artifacts/test-macos"

if [ "$(uname -s)" != "Darwin" ]; then
    echo "Error: this script must run on macOS." >&2
    exit 1
fi

for command_name in npm cargo rustup; do
    if ! command -v "$command_name" >/dev/null 2>&1; then
        echo "Error: $command_name is required." >&2
        exit 1
    fi
done

if ! rustup target list --installed | grep -Fxq "$TARGET"; then
    echo "Error: missing Rust target $TARGET." >&2
    echo "Run: rustup target add $TARGET" >&2
    exit 1
fi

"$SCRIPT_DIR/scripts/prepare-jbs-payload.sh" Release macos

cd "$SCRIPT_DIR"
npm run version:sync
npm run tauri build -- \
    --no-bundle \
    --no-sign \
    --ci \
    --config "$TEST_CONFIG" \
    --target "$TARGET"
npm run tauri bundle -- \
    --bundles app,dmg \
    --ci \
    --config "$TEST_CONFIG" \
    --target "$TARGET"

DMG_PATH="$(find "$BUNDLE_DIR" -maxdepth 1 -type f -name '*.dmg' | sort | head -n 1)"
if [ -z "$DMG_PATH" ]; then
    echo "Error: DMG was not generated in $BUNDLE_DIR." >&2
    exit 1
fi

mkdir -p "$ARTIFACT_DIR"
ARTIFACT_PATH="$ARTIFACT_DIR/$(basename "${DMG_PATH%.dmg}")-adhoc-test.dmg"
cp "$DMG_PATH" "$ARTIFACT_PATH"

echo
echo "Ad-hoc signed test DMG ready: $ARTIFACT_PATH"
echo "This artifact is not notarized and is intended only for test users."
