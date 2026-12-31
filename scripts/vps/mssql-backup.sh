#!/usr/bin/env bash
#
# Nightly SQL Server backup for the Qalam VPS.
#
# SQL Server runs as the Docker container `mssql-emergency` (NOT the native systemd
# install the older docs assumed). Its data + backups live in a Docker volume whose
# host path is BACKUP_DIR_HOST below; inside the container that same directory is
# /var/opt/mssql/backups.
#
# This script issues BACKUP DATABASE to the live instance, then gzips and prunes on the
# HOST path that maps to the volume — so retention actually matches the files on disk.
# (The previous script pruned `*.bak.gz` while the files on disk were plain `*.bak`, so
# nothing was ever deleted and the 40 GB /data disk filled, taking SQL Server down.)
#
# Install:  sudo cp scripts/vps/mssql-backup.sh /usr/local/bin/qalam-mssql-backup.sh
#           sudo chmod 700 /usr/local/bin/qalam-mssql-backup.sh
# Schedule: /etc/cron.d/qalam-mssql-backup  ->  0 2 * * * root /usr/local/bin/qalam-mssql-backup.sh >> /var/log/qalam-mssql-backup.log 2>&1
#
# Verify the config block below against the Phase 0 diagnosis before first install.
set -euo pipefail

# ----------------------------- config ------------------------------------
CONTAINER="${QALAM_MSSQL_CONTAINER:-mssql-emergency}"
# Host path of the container's /var/opt/mssql/backups volume:
BACKUP_DIR_HOST="${QALAM_BACKUP_DIR:-/data/docker/volumes/mssql_emergency_data/_data/backups}"
# The same directory as SQL Server (the container) sees it:
BACKUP_DIR_IN_SQL="${QALAM_BACKUP_DIR_IN_SQL:-/var/opt/mssql/backups}"
SA_PWD_FILE="${QALAM_SA_PWD_FILE:-/root/.mssql-sa}"
RETENTION_DAYS="${QALAM_RETENTION_DAYS:-14}"
DATABASES="${QALAM_DATABASES:-qalam_staging qalam_messaging_staging qalam_prod qalam_messaging_prod}"
# How to reach sqlcmd:
#   host   -> mssql-tools18 installed on the host, connecting to 127.0.0.1,1433 (maps to the container)
#   docker -> exec into the container (use only if the image ships sqlcmd at /opt/mssql-tools18/bin)
SQLCMD_MODE="${QALAM_SQLCMD_MODE:-host}"
HOST_SQLCMD="${QALAM_HOST_SQLCMD:-/opt/mssql-tools18/bin/sqlcmd}"
# --------------------------------------------------------------------------

log() { echo "[$(date -Is)] $*"; }

if [[ ! -r "$SA_PWD_FILE" ]]; then
  log "FATAL: SA password file not readable: $SA_PWD_FILE"; exit 1
fi
# Read the SA password from the root-only file and pass it via the SQLCMDPASSWORD env var
# (sqlcmd reads it automatically). Never put it on the command line with -P: argv is visible
# in `ps` to other users on the host. The value lives only on the VPS, never in this repo.
export SQLCMDPASSWORD
SQLCMDPASSWORD="$(cat "$SA_PWD_FILE")"
TS="$(date +%Y%m%d_%H%M%S)"

run_sqlcmd() {
  local query="$1"
  if [[ "$SQLCMD_MODE" == "docker" ]]; then
    # -e SQLCMDPASSWORD (name only) forwards the value from this script's env without
    # exposing it in the docker exec argv.
    docker exec -i -e SQLCMDPASSWORD "$CONTAINER" /opt/mssql-tools18/bin/sqlcmd \
      -S localhost -U SA -C -b -Q "$query"
  else
    "$HOST_SQLCMD" -S 127.0.0.1,1433 -U SA -C -b -Q "$query"
  fi
}

# 1. Dump each database. BACKUP writes to the path as SQL Server sees it (the volume).
for DB in $DATABASES; do
  OUT_SQL="${BACKUP_DIR_IN_SQL}/${DB}_${TS}.bak"
  log "backing up ${DB} -> ${OUT_SQL}"
  run_sqlcmd "BACKUP DATABASE [${DB}] TO DISK = N'${OUT_SQL}' WITH NOFORMAT, NOINIT, NAME = '${DB}-${TS}', SKIP, NOREWIND, NOUNLOAD, STATS = 10"
done

# 2. Compress on the host (Express edition can't WITH COMPRESSION). A single gzip failure
#    must NOT abort the retention step below, so we swallow per-file errors.
find "$BACKUP_DIR_HOST" -maxdepth 1 -name '*.bak' -type f -print0 | while IFS= read -r -d '' f; do
  gzip -f "$f" || log "WARN gzip failed for $f (age-based prune will still clean it up)"
done

# 3. Retention: delete BOTH .bak and .bak.gz older than N days. Matching both patterns is the
#    fix for the bug that caused the outage — it cleans up regardless of compression state.
find "$BACKUP_DIR_HOST" -maxdepth 1 \( -name '*.bak' -o -name '*.bak.gz' \) -type f -mtime +"${RETENTION_DAYS}" -delete

log "backup complete; retention=${RETENTION_DAYS}d; backups dir usage: $(du -sh "$BACKUP_DIR_HOST" 2>/dev/null | cut -f1)"
