# Operations Runbook

Day-2 procedures for the Qalam staging + production stacks running on the VPS.

All commands assume:
- You are the `deploy` user on the VPS (`sudo -iu deploy`), with `sudo` for the SQL Server / Nginx / Certbot bits.
- Compose project names: `qalam-staging` and `qalam-prod`.
- Compose files: `docker-compose.staging.yml` and `docker-compose.prod.yml` in one repo (e.g. `/opt/qalam-backend/Qalam`).

---

## 1. Apply a migration to production (the canonical release flow)

Production has `MIGRATE_ON_STARTUP=false`. Migrations are applied manually, in a window you control.

```bash
# 1. On your laptop / CI: ship the new migration in a tagged release.
#    git push origin v0.2.0

# 2. On the VPS, fetch the tag in staging FIRST and run staging through it.
cd /opt/qalam-backend/Qalam
git fetch --tags && git checkout v0.2.0
docker compose -f docker-compose.staging.yml -p qalam-staging --env-file .env.staging up -d --build
# Staging auto-migrates; smoke-test it before touching prod.

# 3. Once staging is green, do the same in prod — but apply migrations explicitly first.
cd /opt/qalam-backend/Qalam
git fetch --tags && git checkout v0.2.0

# Rebuild the image but don't start it yet.
docker compose -f docker-compose.prod.yml -p qalam-prod --env-file .env.prod build qalam-api

# Run a throwaway container that ONLY applies migrations, with the prod connection string.
docker compose -f docker-compose.prod.yml -p qalam-prod --env-file .env.prod \
  run --rm \
  -e MIGRATE_ON_STARTUP=true \
  -e SEED_DEFAULT_ADMIN=false \
  qalam-api bash -lc 'echo "Migration run completes when the API logs Database migrations applied successfully then we Ctrl-C"; dotnet Qalam.Api.dll &
                       APP_PID=$!
                       while ! grep -q "Database migrations applied successfully" /app/Logs/log-*.txt 2>/dev/null; do sleep 2; done
                       kill $APP_PID || true'

# 4. Bring the long-lived prod stack back up with the new image.
docker compose -f docker-compose.prod.yml -p qalam-prod --env-file .env.prod up -d
docker compose -p qalam-prod logs -f qalam-api
# Expect: "Skipping auto-migration in Production (MIGRATE_ON_STARTUP=false)"
```

If the migration fails: the throwaway container exits non-zero, **prod stays on the old image**, and you investigate at leisure.

---

## 2. Nightly backup, offsite copy, disk alert

> **SQL runs as the `mssql-emergency` Docker container.** Backups live in its volume — host
> path `/data/docker/volumes/mssql_emergency_data/_data/backups`, which inside the container is
> `/var/opt/mssql/backups`. `/data` is a separate **40 GB** disk. All three scripts are
> version-controlled in [`scripts/vps/`](../scripts/vps/); install them per
> [`deployment/01-sql-server-install.md`](./deployment/01-sql-server-install.md) §8.

- **Backup** (`qalam-mssql-backup.sh`, 02:00): dumps all four DBs to the volume, gzips, and prunes
  **both** `*.bak` and `*.bak.gz` older than 14 days. (The old script pruned only `*.bak.gz` while
  the dumps were plain `*.bak`, so nothing was deleted and `/data` filled — see §Troubleshooting.)
- **Offsite** (`qalam-mssql-offsite.sh`, 02:30): `rclone copy` of the `.bak.gz` to Wasabi bucket
  `qalam-db-backups` (append-only; remote retention via the bucket's lifecycle policy).
- **Disk alert** (`qalam-disk-alert.sh`, every 15 min): warns when `/data` or `/` crosses 80 %.

Check backups ran last night:

```bash
ls -lh /data/docker/volumes/mssql_emergency_data/_data/backups/*.bak.gz | sort -k9 | tail -8
sudo tail /var/log/qalam-mssql-backup.log
rclone ls wasabi:qalam-db-backups | tail        # offsite present?
```

Manual run (use when you're about to do something risky):

```bash
sudo /usr/local/bin/qalam-mssql-backup.sh
```

---

## 3. Restore from backup (drill or real)

> SQL Server sees the backups dir as `/var/opt/mssql/backups` (the container path); the host sees
> it as `/data/docker/volumes/mssql_emergency_data/_data/backups`. `gunzip` on the host path, then
> `RESTORE ... FROM DISK` using the **container** path.

```bash
BK=/data/docker/volumes/mssql_emergency_data/_data/backups

# 1. Pick a backup and decompress it (host path).
ls "$BK"/qalam_prod_*.bak.gz | tail -3
sudo gunzip -k "$BK"/qalam_prod_20260513_020003.bak.gz
# Leaves both the .bak.gz and a usable .bak.

# 2. Restore into a SCRATCH database (never overwrite live prod from this script).
#    sqlcmd runs INSIDE the container so the DISK paths resolve.
docker exec -i mssql-emergency /opt/mssql-tools18/bin/sqlcmd \
  -S localhost -U SA -P "$(sudo cat /root/.mssql-sa)" -C <<'SQL'
RESTORE FILELISTONLY FROM DISK = N'/var/opt/mssql/backups/qalam_prod_20260513_020003.bak';
GO
-- Note the LogicalName values from the output and use them below.
RESTORE DATABASE [qalam_restore_test]
  FROM DISK = N'/var/opt/mssql/backups/qalam_prod_20260513_020003.bak'
  WITH
    MOVE 'qalam_prod'     TO '/var/opt/mssql/data/qalam_restore_test.mdf',
    MOVE 'qalam_prod_log' TO '/var/opt/mssql/data/qalam_restore_test_log.ldf',
    REPLACE, RECOVERY;
GO

-- Spot-check
SELECT COUNT(*) FROM [qalam_restore_test].dbo.AspNetUsers;
GO

-- Cleanup when done.
DROP DATABASE qalam_restore_test;
GO
SQL
```

**Real disaster restore into prod** is the same with `MOVE ... qalam_prod.mdf` and `WITH REPLACE`. Coordinate downtime, stop the API stack first:

```bash
docker compose -p qalam-prod down
# Restore via the SQL block above using qalam_prod / qalam_messaging_prod targets.
docker compose -f docker-compose.prod.yml -p qalam-prod --env-file .env.prod up -d
```

---

## 4. Rotate the JWT secret

This invalidates **every** outstanding access + refresh token immediately. Users will be forced to re-login. Communicate accordingly.

```bash
cd /opt/qalam-backend/Qalam
NEW_SECRET="$(openssl rand -base64 48)"
sed -i "s|^JWT_SECRET=.*|JWT_SECRET=${NEW_SECRET}|" .env.prod

docker compose -f docker-compose.prod.yml -p qalam-prod --env-file .env.prod up -d --force-recreate qalam-api
# Old tokens → 401 once the container is up.
```

Repeat the same for staging when needed (`.env.staging` in the same repo).

---

## 5. Rotate the SQL Server login password

Change the password in SQL, then update the env file and restart the API + messaging containers (RabbitMQ doesn't touch SQL).

```bash
# 1. Change the password in SQL
NEW_PWD="$(openssl rand -base64 24)"
sudo bash -c "sqlcmd -S 127.0.0.1 -U SA -P \"\$(cat /root/.mssql-sa)\" -C -Q \"ALTER LOGIN qalam_prod_user WITH PASSWORD = '${NEW_PWD}'\""

# 2. Update the env file (both connection strings use the same login).
cd /opt/qalam-backend/Qalam
sed -i "s|Password=[^;]*;Encrypt=True|Password=${NEW_PWD};Encrypt=True|g" .env.prod
# Sanity-check the substitution happened.
grep -c "Password=${NEW_PWD}" .env.prod   # expect: 2

# 3. Recreate API + messaging containers (RabbitMQ doesn't need it).
docker compose -f docker-compose.prod.yml -p qalam-prod --env-file .env.prod up -d --force-recreate qalam-api messaging-api
```

---

## 6. Renew TLS certs

Certbot installs a systemd timer (`systemctl list-timers | grep certbot`) that runs twice daily and renews anything in the < 30-day window. Confirm it works:

```bash
sudo certbot renew --dry-run
```

Force a renewal manually if needed:

```bash
sudo certbot renew --force-renewal -d api-staging.qalam.net.sa
sudo systemctl reload nginx
```

---

## 7. Promote a staging build to production

The build is a git tag; the data is not promoted.

```bash
TAG=v0.2.0

# Staging — already on the tag from your release flow.
cd /opt/qalam-backend/Qalam
git log -1 --decorate     # confirm HEAD is at the tag

# Production
cd /opt/qalam-backend/Qalam
git fetch --tags
git checkout "$TAG"
# Run the migration procedure from §1, then up -d.
```

**Do not copy staging data into prod.** Promote code, not data.

---

## 8. Common log lookups

```bash
# All recent prod logs (last 1000 lines)
docker compose -p qalam-prod logs --tail=1000 qalam-api

# Follow live
docker compose -p qalam-prod logs -f qalam-api

# Search for migration history at boot
docker compose -p qalam-prod logs qalam-api | grep -E "migration|Database"

# Verify the enrollment expiration background service is alive
docker compose -p qalam-prod logs qalam-api | grep EnrollmentExpirationService

# Persistent file logs (mounted volume on the host)
docker volume inspect qalam-prod_app_logs --format '{{.Mountpoint}}'
sudo tail -F "$(docker volume inspect qalam-prod_app_logs --format '{{.Mountpoint}}')/log-$(date +%Y%m%d).txt"
```

---

## 9. Stack lifecycle commands

| Action | Staging | Production |
|--------|---------|------------|
| Bring up | `cd /opt/qalam-backend/Qalam && docker compose -f docker-compose.staging.yml -p qalam-staging --env-file .env.staging up -d --build` | `cd /opt/qalam-backend/Qalam && docker compose -f docker-compose.prod.yml -p qalam-prod --env-file .env.prod up -d` |
| Restart API only | `docker compose -p qalam-staging restart qalam-api` | `docker compose -p qalam-prod restart qalam-api` |
| Tail logs | `docker compose -p qalam-staging logs -f qalam-api` | `docker compose -p qalam-prod logs -f qalam-api` |
| Stop (keep data) | `docker compose -p qalam-staging stop` | `docker compose -p qalam-prod stop` |
| Bring down (keep volumes) | `docker compose -p qalam-staging down` | `docker compose -p qalam-prod down` |
| Delete EVERYTHING incl. data | `docker compose -p qalam-staging down -v` | **NEVER** without an offsite backup |

---

## 10. Common failure modes

| Symptom | First thing to check |
|---------|----------------------|
| API container restarting in a loop | `docker compose -p qalam-prod logs qalam-api` — usually bad connection string or SQL Server down |
| 502 Bad Gateway from Nginx | Is the API container up? `curl http://127.0.0.1:8080/health` from the VPS host |
| 401 on every request right after a deploy | JWT secret changed; expected for in-flight tokens. If unexpected, check `.env.prod` for an accidental edit |
| `Database 'qalam_prod' is not accessible` | SQL login password drifted between SQL and `.env.prod`. Run §5 |
| Migrations didn't apply but prod just got restarted | Check `MIGRATE_ON_STARTUP=false` — that's the gate doing its job. Run §1 |
| Backups stopped / growing without bound | `sudo tail /var/log/qalam-mssql-backup.log`. Causes: disk full; SA password rotated without updating `/root/.mssql-sa`; or a stale retention pattern not matching the files (must prune **both** `*.bak` and `*.bak.gz` — see §2). Check `df -h /data` and `du -sh /data/docker/volumes/mssql_emergency_data/_data/backups`. |
| SQL container crash-loops: `PAL initialization failed. Error: 101` / `Unable to read instance id` | `/data` filled to 100 % and truncated the instance-id file. **Recovery:** free `/data` (delete old `.bak`, keep newest 1–2), then `cp -a <vol>/.system <vol>/.system.bak.$(date +%F)`, `mv <vol>/.system/instance_id <vol>/.system/instance_id.broken`, `docker start mssql-emergency`. SQL regenerates the file on boot; databases are untouched (it only governs sequential-GUID continuity). `<vol>` = `/data/docker/volumes/mssql_emergency_data/_data`. |
| `no space left on device` / huge syslog | `sudo ls -lhS /var/log/syslog*` — delete oversized `syslog.1`, then `sudo bash scripts/vps/setup-logging-limits.sh` (see [`deployment/07-vps-logging-limits.md`](./deployment/07-vps-logging-limits.md)) |
| Certbot renewal failing | DNS record gone, or port 80 not reachable. `sudo certbot renew --dry-run -v` for the full trace |

---

## 11. Useful one-shots

```bash
# Disk usage by Docker
docker system df

# Reclaim space (safe — won't touch named volumes)
docker system prune -f

# How big are the backups (container volume on the 40 GB /data disk)
du -sh /data/docker/volumes/mssql_emergency_data/_data/backups

# List active connections per database
sqlcmd -S 127.0.0.1 -U SA -P "$(sudo cat /root/.mssql-sa)" -C -Q \
  "SELECT DB_NAME(dbid) AS db, COUNT(*) AS sessions FROM sys.sysprocesses WHERE dbid > 0 GROUP BY dbid;"

# Show pending migrations for a DB (run on the VPS host, requires dotnet ef tools)
# Easiest path: connect with sqlcmd and query __EFMigrationsHistory directly.
sqlcmd -S 127.0.0.1 -U qalam_prod_user -P '...' -d qalam_prod -C -Q \
  "SELECT TOP 5 MigrationId, ProductVersion FROM __EFMigrationsHistory ORDER BY MigrationId DESC;"
```
