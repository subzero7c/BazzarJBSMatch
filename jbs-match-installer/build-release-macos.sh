#!/usr/bin/env bash
set -Eeuo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
if [ "$(uname -s)" != "Darwin" ]; then
    echo "Error: this script must run on macOS." >&2
    exit 1
fi

"$SCRIPT_DIR/scripts/prepare-jbs-payload.sh" Release macos
exec "$SCRIPT_DIR/build.sh" --prod "$@"
