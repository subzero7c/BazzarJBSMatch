#!/usr/bin/env bash
set -Eeuo pipefail

SERVICE="${SERVICE:-bazaarplusplus-jbs-server}"
DIR="${DIR:-/opt/bazaarplusplus-jbs-server/current/jbs-server}"
BIN="${BIN:-$DIR/jbs-server}"
NEW="${1:-${NEW:-/www/wwwroot/jbs-server-linux-amd64}}"
HEALTH_URL="${HEALTH_URL:-http://127.0.0.1:8787/health}"
EXPECTED_SHA256="${EXPECTED_SHA256:-}"
BACKUP="$DIR/jbs-server.backup.$(date +%Y%m%d-%H%M%S)"
STAGED="$DIR/jbs-server.new"

log() {
    printf '\n=== %s ===\n' "$1"
}

rollback() {
    log "部署失败，回滚旧版本"
    systemctl stop "$SERVICE" >/dev/null 2>&1 || true
    if [ -f "$BACKUP" ]; then
        cp -a "$BACKUP" "$BIN"
        systemctl start "$SERVICE" || true
    fi
    journalctl -u "$SERVICE" -n 100 --no-pager || true
}

if [ "${EUID:-$(id -u)}" -ne 0 ]; then
    echo "错误：请使用 root 用户运行此脚本。" >&2
    exit 1
fi

if [ ! -f "$NEW" ]; then
    echo "错误：找不到新服务器文件：$NEW" >&2
    exit 1
fi

if [ ! -f "$BIN" ]; then
    echo "错误：找不到当前服务器文件：$BIN" >&2
    exit 1
fi

if ! systemctl cat "$SERVICE" >/dev/null 2>&1; then
    echo "错误：找不到 systemd 服务：$SERVICE" >&2
    exit 1
fi

log "校验新文件"
FILE_INFO="$(file "$NEW")"
printf '%s\n' "$FILE_INFO"
case "$FILE_INFO" in
    *"ELF 64-bit"*"x86-64"*) ;;
    *)
        echo "错误：新文件不是 Linux x86_64 ELF 可执行文件。" >&2
        exit 1
        ;;
esac

ACTUAL_SHA256="$(sha256sum "$NEW" | awk '{print $1}')"
printf 'SHA-256: %s\n' "$ACTUAL_SHA256"
if [ -n "$EXPECTED_SHA256" ] && [ "$ACTUAL_SHA256" != "$EXPECTED_SHA256" ]; then
    echo "错误：SHA-256 与 EXPECTED_SHA256 不一致。" >&2
    exit 1
fi

log "备份旧版本"
cp -a "$BIN" "$BACKUP"
printf '备份位置：%s\n' "$BACKUP"

trap rollback ERR

log "停止旧服务"
systemctl stop "$SERVICE"

log "安装新版本"
rm -f "$STAGED"
install -m 0755 "$NEW" "$STAGED"
chown --reference="$BIN" "$STAGED"
mv -f "$STAGED" "$BIN"

log "启动新服务"
systemctl start "$SERVICE"
systemctl is-active --quiet "$SERVICE"

log "健康检查"
HEALTHY=false
for _ in {1..20}; do
    if curl -fsS --max-time 3 "$HEALTH_URL"; then
        HEALTHY=true
        break
    fi
    sleep 1
done
printf '\n'
if [ "$HEALTHY" != true ]; then
    echo "错误：服务器未通过健康检查：$HEALTH_URL" >&2
    false
fi

trap - ERR

log "部署成功"
systemctl status "$SERVICE" --no-pager
journalctl -u "$SERVICE" -n 30 --no-pager
