#!/usr/bin/env bash
set -Eeuo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
case "$(uname -s)" in
    MINGW*|MSYS*|CYGWIN*) ;;
    *)
        echo "Error: this script must run from Git Bash on Windows." >&2
        exit 1
        ;;
esac

"$SCRIPT_DIR/scripts/prepare-jbs-payload.sh" Debug windows
cd "$SCRIPT_DIR"
npm install
npm run tauri dev -- --config src-tauri/tauri.windows.conf.json
