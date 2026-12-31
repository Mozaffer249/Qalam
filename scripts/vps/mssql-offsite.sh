#!/usr/bin/env bash
#
# Daily OFFSITE copy of SQL Server backups to Wasabi (S3-compatible).
# Local backups die with the VPS; this pushes the compressed dumps to object storage.
#
# One-time setup on the VPS (uses the WASABI_* values already in .env.staging):
#   rclone config
#     name:     wasabi
#     type:     s3
#     provider: Wasabi
#     access_key_id / secret_access_key:  from WASABI_ACCESS_KEY_ID / WASABI_ACCESS_KEY_SECRET
#     endpoint: from WASABI_ENDPOINT (e.g. s3.ap-southeast-1.wasabisys.com)
#   # rclone stores creds at /root/.config/rclone/rclone.conf (chmod 600). NEVER commit that file.
#   # Create a DEDICATED bucket first (not the certificates bucket):
#   rclone mkdir wasabi:qalam-db-backups
#   # Set a lifecycle rule on that bucket for remote retention (e.g. 90 days).
#
# Install:  sudo cp scripts/vps/mssql-offsite.sh /usr/local/bin/qalam-mssql-offsite.sh
#           sudo chmod 700 /usr/local/bin/qalam-mssql-offsite.sh
# Schedule: /etc/cron.d/qalam-mssql-offsite  ->  30 2 * * * root /usr/local/bin/qalam-mssql-offsite.sh >> /var/log/qalam-offsite.log 2>&1
# (02:30 — after the 02:00 backup has compressed the dumps.)
set -euo pipefail

BACKUP_DIR_HOST="${QALAM_BACKUP_DIR:-/data/docker/volumes/mssql_emergency_data/_data/backups}"
RCLONE_REMOTE="${QALAM_RCLONE_REMOTE:-wasabi:qalam-db-backups}"
# Only push recent files so we don't re-scan the whole dir each night:
MAX_AGE="${QALAM_OFFSITE_MAX_AGE:-2d}"

log() { echo "[$(date -Is)] $*"; }

command -v rclone >/dev/null 2>&1 || { log "FATAL: rclone not installed"; exit 1; }

# `copy` (not `sync`) is deliberate: offsite is append-only, so pruning the LOCAL copy never
# deletes the remote. Remote retention is handled by the bucket's lifecycle policy instead.
rclone copy "$BACKUP_DIR_HOST" "$RCLONE_REMOTE" \
  --max-age "$MAX_AGE" \
  --include '*.bak.gz' \
  --transfers 2 --checksum --log-level INFO

log "offsite copy complete -> ${RCLONE_REMOTE}"
