#!/usr/bin/env bash
#
# Disk-usage alert for the Qalam VPS. Warns when a filesystem crosses a threshold, so the
# box can never silently fill to 100 % again (which is what truncated SQL Server's
# instance_id file and took staging down on 2026-12-30).
#
# Alerts once on threshold crossing (de-duped via a state flag) and sends one all-clear when
# usage drops back below. Always logs to syslog (`logger`); optionally posts to a webhook
# and/or emails, if configured via the env vars below.
#
# Install:  sudo cp scripts/vps/disk-alert.sh /usr/local/bin/qalam-disk-alert.sh
#           sudo chmod 700 /usr/local/bin/qalam-disk-alert.sh
# Schedule: /etc/cron.d/qalam-disk-alert  ->  */15 * * * * root QALAM_ALERT_EMAIL=ops@example.com /usr/local/bin/qalam-disk-alert.sh
#           (or set QALAM_ALERT_WEBHOOK=https://hooks.slack.com/... for a chat ping)
set -euo pipefail

THRESHOLD="${QALAM_DISK_THRESHOLD:-80}"      # percent
MOUNTS="${QALAM_DISK_MOUNTS:-/data /}"
STATE_DIR="${QALAM_ALERT_STATE_DIR:-/var/lib/qalam-disk-alert}"
WEBHOOK="${QALAM_ALERT_WEBHOOK:-}"           # optional: POST {"text": "..."}
EMAIL="${QALAM_ALERT_EMAIL:-}"               # optional: needs `mail`/`mailx` on the host

mkdir -p "$STATE_DIR"

notify() {
  local msg="$1"
  logger -t qalam-disk-alert "$msg" || true
  if [[ -n "$WEBHOOK" ]]; then
    local body
    body="$(printf '%s' "$msg" | python3 -c 'import json,sys; print(json.dumps({"text": sys.stdin.read()}))' 2>/dev/null || printf '{"text":"disk alert"}')"
    curl -fsS -m 10 -X POST -H 'Content-Type: application/json' --data "$body" "$WEBHOOK" >/dev/null 2>&1 || true
  fi
  if [[ -n "$EMAIL" ]] && command -v mail >/dev/null 2>&1; then
    printf '%s\n' "$msg" | mail -s "[Qalam] disk alert on $(hostname)" "$EMAIL" || true
  fi
}

for m in $MOUNTS; do
  use="$(df -P "$m" 2>/dev/null | awk 'NR==2 {gsub("%","",$5); print $5}')"
  [[ -z "${use:-}" ]] && continue
  key="$(printf '%s' "$m" | tr '/ ' '__')"
  flag="${STATE_DIR}/alerted${key}"
  if (( use >= THRESHOLD )); then
    if [[ ! -f "$flag" ]]; then
      notify "DISK WARNING: ${m} at ${use}% (threshold ${THRESHOLD}%) on $(hostname). Free space before SQL Server is affected."
      touch "$flag"
    fi
  else
    if [[ -f "$flag" ]]; then
      notify "DISK RECOVERED: ${m} back to ${use}% on $(hostname)."
      rm -f "$flag"
    fi
  fi
done
