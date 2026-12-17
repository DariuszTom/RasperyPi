#!/usr/bin/env bash
# Run ON the Raspberry Pi from the directory containing the published binary + this deploy folder.
# Usage: sudo ./deploy/install.sh <path-to-publish-dir>
set -euo pipefail

PUBLISH_DIR="${1:-./publish}"
APP_DIR=/opt/piproxy
CFG_DIR=/etc/piproxy

id -u piproxy &>/dev/null || useradd --system --no-create-home --shell /usr/sbin/nologin piproxy

mkdir -p "$APP_DIR" "$CFG_DIR"
cp -r "$PUBLISH_DIR"/. "$APP_DIR"/
chmod +x "$APP_DIR/PiProxy"
chown -R piproxy:piproxy "$APP_DIR"

if [ ! -f "$CFG_DIR/piproxy.env" ]; then
  cp "$(dirname "$0")/piproxy.env.example" "$CFG_DIR/piproxy.env"
  sed -i "s|CHANGE_ME|$(openssl rand -base64 32)|" "$CFG_DIR/piproxy.env"
  chmod 600 "$CFG_DIR/piproxy.env"
  echo "Generated API key written to $CFG_DIR/piproxy.env"
fi

cp "$(dirname "$0")/piproxy.service" /etc/systemd/system/piproxy.service
systemctl daemon-reload
systemctl enable --now piproxy
systemctl status piproxy --no-pager
