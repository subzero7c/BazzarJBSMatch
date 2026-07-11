#!/usr/bin/env bash
set -Eeuo pipefail

if [ "$#" -ne 2 ]; then
    echo "Usage: $0 <Debug|Release> <macos|windows>" >&2
    exit 1
fi

CONFIGURATION="$1"
PLATFORM="$2"
SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
INSTALLER_DIR="$(cd "$SCRIPT_DIR/.." && pwd)"
REPO_DIR="$(cd "$INSTALLER_DIR/.." && pwd)"
MOD_DIR="$REPO_DIR/jbs-match-mod"
MOD_PROJECT="$MOD_DIR/src/BazaarPlusPlus.JBSMatch/BazaarPlusPlus.JBSMatch.csproj"
PAYLOAD_ROOT="$INSTALLER_DIR/src-tauri/resources/SourceForBuild/$PLATFORM"
PLUGIN_DIR="$PAYLOAD_ROOT/BepInEx/plugins/BazzarJBSMatch"
ZIP_DIR="$INSTALLER_DIR/src-tauri/resources/BepInExSource/$PLATFORM"
ZIP_PATH="$ZIP_DIR/BepInEx.zip"

case "$CONFIGURATION" in
    Debug|Release) ;;
    *)
        echo "Error: configuration must be Debug or Release." >&2
        exit 1
        ;;
esac

case "$PLATFORM" in
    macos|windows) ;;
    *)
        echo "Error: platform must be macos or windows." >&2
        exit 1
        ;;
esac

for command_name in dotnet rsync; do
    if ! command -v "$command_name" >/dev/null 2>&1; then
        echo "Error: $command_name is required." >&2
        exit 1
    fi
done

echo "==> Building JBSMatch mod ($CONFIGURATION)"
dotnet build "$MOD_PROJECT" -c "$CONFIGURATION"

MOD_OUTPUT="$MOD_DIR/src/BazaarPlusPlus.JBSMatch/bin/$CONFIGURATION/netstandard2.1"
rm -rf "$PLUGIN_DIR/server"
mkdir -p "$PLUGIN_DIR/locales" "$PLUGIN_DIR/web" "$ZIP_DIR"
install -m 0644 "$MOD_OUTPUT/BazaarPlusPlus.JBSMatch.dll" "$PLUGIN_DIR/BazaarPlusPlus.JBSMatch.dll"
printf 'v1.0.0\n' >"$PLUGIN_DIR/BazaarPlusPlus.JBSMatch.version"
install -m 0644 "$MOD_DIR/locales/zh-CN.json" "$PLUGIN_DIR/locales/zh-CN.json"
install -m 0644 "$MOD_DIR/locales/en-US.json" "$PLUGIN_DIR/locales/en-US.json"

rsync -a --delete "$MOD_DIR/web/" "$PLUGIN_DIR/web/"

echo "==> Rebuilding $PLATFORM BepInEx payload"
rm -f "$ZIP_PATH"
if [ "$PLATFORM" = "macos" ]; then
    if ! command -v zip >/dev/null 2>&1; then
        echo "Error: zip is required on macOS." >&2
        exit 1
    fi
    (
        cd "$PAYLOAD_ROOT"
        zip -qry -X "$ZIP_PATH" . -x '*.DS_Store'
    )
else
    if ! command -v tar >/dev/null 2>&1; then
        echo "Error: Windows tar is required." >&2
        exit 1
    fi
    tar -a -cf "$ZIP_PATH" -C "$PAYLOAD_ROOT" .
fi

echo "Payload ready: $ZIP_PATH"
