# SQL Server Install Guide — Ubuntu 22.04

> **Deployment · Step 1 of 5** · [Index](./README.md) · Next: run [`sql-bootstrap-qalam.sql`](./sql-bootstrap-qalam.sql), then [02-after-sql-bootstrap.md](./02-after-sql-bootstrap.md)

Installs SQL Server 2022 natively on the VPS, listening on **127.0.0.1:1433 only**, and creates the four databases + two SQL logins used by the staging and production stacks.

The database engine is **not** exposed to the internet. Containers reach it via `host.docker.internal`, which the compose files map back to the host loopback.

Run all commands as a user with `sudo` (don't run the whole script as root unless noted).

---

## 1. Prerequisites

Confirm the OS and that the VPS has at least **2 GB RAM** (SQL Server's hard minimum is 2 GB; 4 GB+ recommended once both stacks run).

```sh
lsb_release -a               # Ubuntu 22.04 LTS expected
free -h                      # 2 GB RAM minimum, 4 GB+ recommended
df -h /var                   # need ~6 GB free for the install + system DBs
sudo apt update && sudo apt upgrade -y
```

If you don't already have `curl`, `gnupg`, `apt-transport-https`:

```sh
sudo apt install -y curl gnupg apt-transport-https ca-certificates
```

---

## 2. Add Microsoft's apt repository

```sh
curl -fsSL https://packages.microsoft.com/keys/microsoft.asc \
  | sudo gpg --dearmor -o /etc/apt/trusted.gpg.d/microsoft.gpg

curl -fsSL https://packages.microsoft.com/config/ubuntu/22.04/mssql-server-2022.list \
  | sudo tee /etc/apt/sources.list.d/mssql-server-2022.list

curl -fsSL https://packages.microsoft.com/config/ubuntu/22.04/prod.list \
  | sudo tee /etc/apt/sources.list.d/msprod.list

sudo apt update
```

---

## 3. Install the server

```sh
sudo apt install -y mssql-server
```

Then run the interactive setup. Choose **Developer edition** if this VPS hosts only staging-data; choose **Express** for tiny production loads (10 GB per-DB cap); license **Standard** for real production usage. Set a strong SA password — Microsoft requires 8+ chars with mixed case, digit, and symbol.

```sh
sudo /opt/mssql/bin/mssql-conf setup
```

Save the SA password somewhere safe on the host only:

```sh
sudo touch /root/.mssql-sa && sudo chmod 600 /root/.mssql-sa
echo 'YOUR_SA_PASSWORD' | sudo tee /root/.mssql-sa > /dev/null
```

Verify the service is running:

```sh
systemctl status mssql-server   # expect "active (running)"
```

---

## 4. Install the client tools (sqlcmd / bcp)

```sh
sudo apt install -y mssql-tools18 unixodbc-dev
echo 'export PATH="$PATH:/opt/mssql-tools18/bin"' >> ~/.bashrc
source ~/.bashrc
sqlcmd -?              # confirm sqlcmd is on PATH
```

---

## 5. Bind the listener (0.0.0.0, UFW blocks external)

SQL Server's default `0.0.0.0:1433` bind is what we want — Docker containers reach the host via `host.docker.internal` (which resolves to the docker bridge IP, e.g. `172.17.0.1`, **not** `127.0.0.1`). Binding to loopback-only would make SQL unreachable from containers.

External exposure is prevented at the firewall layer: **UFW must NOT have an allow rule for 1433**. Combined with no cloud-provider firewall rule for 1433, that keeps the database completely unreachable from the public internet despite the 0.0.0.0 bind.

```sh
sudo /opt/mssql/bin/mssql-conf set network.ipaddress 0.0.0.0
sudo /opt/mssql/bin/mssql-conf set network.tcpport 1433
sudo systemctl restart mssql-server
```

Verify SQL is listening:

```sh
ss -tlnp | grep 1433
# Expected:  LISTEN 0 ... 0.0.0.0:1433 ... users:(("sqlservr",...))
```

Verify UFW exposes 1433 ONLY to docker bridges, not to the world:

```sh
# Required: allow docker bridge subnets to reach SQL (containers connect via host.docker.internal)
sudo ufw allow from 172.16.0.0/12 to any port 1433 comment 'docker bridges -> mssql'
sudo ufw reload
sudo ufw status verbose
# Expect a rule like:  1433  ALLOW IN  172.16.0.0/12
# Public 80/443/22 stay open; nothing else.
```

Without this rule, containers will get "TCP Provider, error: 40 - Could not open a connection to SQL Server" because UFW drops the docker-bridge → host:1433 traffic even though SQL is listening. The 172.16.0.0/12 CIDR covers every default + compose-created Docker bridge network.

Confirm from another machine that 1433 is not reachable from the internet:

```sh
# Run this from your laptop, NOT the VPS:
nc -zv 8.213.80.90 1433
# Expected: "Connection refused" or timeout. If it connects, UFW is misconfigured — fix before continuing.
```

If your VPS provider has its own firewall (e.g., Hostinger / Alibaba security group), make sure 1433 is NOT in the allow list either. The database is now reachable from:

- The host itself (sqlcmd as root)
- Docker containers via `host.docker.internal:1433`

…and from nowhere else.

---

## 6. Create the four databases and two SQL logins

This deployment uses SQL login password **`Qalam@2026`** for both `qalam_staging_user` and `qalam_prod_user` (same password, separate logins and databases). Put the same value in:

- Same repo, e.g. `/opt/qalam-backend/Qalam/.env.staging` → `Password=Qalam@2026` (staging DBs)
- Same repo, `.env` or `.env.prod` → `Password=Qalam@2026` (prod DBs)

> **Security:** `Qalam@2026` is documented here for your current VPS setup. Rotate to unique strong passwords per environment before real production traffic.

### Option A — Run the bootstrap script (recommended)

From your existing repo root on the VPS (e.g. `/opt/qalam-backend/Qalam`):

```sh
cd /opt/qalam-backend/Qalam   # adjust path to your clone

sqlcmd -S 127.0.0.1 -U SA -P "$(sudo cat /root/.mssql-sa)" -C -i docs/deployment/sql-bootstrap-qalam.sql
```

**Next:** [`02-after-sql-bootstrap.md`](./02-after-sql-bootstrap.md) — verify logins, configure `.env.staging`, start Docker, Nginx, and HTTPS.

The script is idempotent: safe to re-run if you only created `qalam_staging` earlier or need to reset passwords.

### Option B — Interactive sqlcmd (paste SQL only)

```sh
sqlcmd -S 127.0.0.1 -U SA -P "$(sudo cat /root/.mssql-sa)" -C
```

At the `1>` prompt, paste **only SQL** (not shell commands). End with `EXIT`.

```sql
IF NOT EXISTS (SELECT 1 FROM sys.databases WHERE name = 'qalam_staging')
    CREATE DATABASE qalam_staging;
GO
IF NOT EXISTS (SELECT 1 FROM sys.databases WHERE name = 'qalam_messaging_staging')
    CREATE DATABASE qalam_messaging_staging;
GO
IF NOT EXISTS (SELECT 1 FROM sys.databases WHERE name = 'qalam_prod')
    CREATE DATABASE qalam_prod;
GO
IF NOT EXISTS (SELECT 1 FROM sys.databases WHERE name = 'qalam_messaging_prod')
    CREATE DATABASE qalam_messaging_prod;
GO

IF NOT EXISTS (SELECT 1 FROM sys.server_principals WHERE name = 'qalam_staging_user')
    CREATE LOGIN qalam_staging_user WITH PASSWORD = 'Qalam@2026';
ELSE
    ALTER LOGIN qalam_staging_user WITH PASSWORD = 'Qalam@2026';
GO

USE qalam_staging;
GO
IF NOT EXISTS (SELECT 1 FROM sys.database_principals WHERE name = 'qalam_staging_user')
BEGIN
    CREATE USER qalam_staging_user FOR LOGIN qalam_staging_user;
    ALTER ROLE db_owner ADD MEMBER qalam_staging_user;
END
GO

USE qalam_messaging_staging;
GO
IF NOT EXISTS (SELECT 1 FROM sys.database_principals WHERE name = 'qalam_staging_user')
BEGIN
    CREATE USER qalam_staging_user FOR LOGIN qalam_staging_user;
    ALTER ROLE db_owner ADD MEMBER qalam_staging_user;
END
GO

USE master;
GO
IF NOT EXISTS (SELECT 1 FROM sys.server_principals WHERE name = 'qalam_prod_user')
    CREATE LOGIN qalam_prod_user WITH PASSWORD = 'Qalam@2026';
ELSE
    ALTER LOGIN qalam_prod_user WITH PASSWORD = 'Qalam@2026';
GO

USE qalam_prod;
GO
IF NOT EXISTS (SELECT 1 FROM sys.database_principals WHERE name = 'qalam_prod_user')
BEGIN
    CREATE USER qalam_prod_user FOR LOGIN qalam_prod_user;
    ALTER ROLE db_owner ADD MEMBER qalam_prod_user;
END
GO

USE qalam_messaging_prod;
GO
IF NOT EXISTS (SELECT 1 FROM sys.database_principals WHERE name = 'qalam_prod_user')
BEGIN
    CREATE USER qalam_prod_user FOR LOGIN qalam_prod_user;
    ALTER ROLE db_owner ADD MEMBER qalam_prod_user;
END
GO

EXIT
```

### Verify objects exist (from bash, not inside `1>`)

```sh
sqlcmd -S 127.0.0.1 -U SA -P "$(sudo cat /root/.mssql-sa)" -C -Q "
SELECT name FROM sys.server_principals WHERE name IN ('qalam_staging_user','qalam_prod_user');
SELECT name FROM sys.databases WHERE name IN ('qalam_staging','qalam_messaging_staging','qalam_prod','qalam_messaging_prod');
"
```

Expect **2** login rows and **4** database rows.

Each login is `db_owner` **only on its own two databases** — cross-environment access is blocked at the SQL layer.

---

## 7. Smoke test the new logins

Run these from the **shell** (`root@...:~#`), **not** inside interactive `sqlcmd` (`1>`).

```sh
sqlcmd -S 127.0.0.1 -U qalam_staging_user -P 'Qalam@2026' -d qalam_staging -C -Q "SELECT @@VERSION; SELECT DB_NAME();"
sqlcmd -S 127.0.0.1 -U qalam_prod_user    -P 'Qalam@2026'    -d qalam_prod    -C -Q "SELECT @@VERSION; SELECT DB_NAME();"
```

Both should print the SQL Server 2022 banner and `qalam_staging` / `qalam_prod`.

Confirm the staging user **cannot** see the prod DB:

```sh
sqlcmd -S 127.0.0.1 -U qalam_staging_user -P 'Qalam@2026' -d qalam_prod -C -Q "SELECT 1"
# Expected: error 916 — "The server principal ... is not able to access the database 'qalam_prod' under the current security context."
```

### Connection string examples (for `.env` files)

Staging (`Password=Qalam@2026`):

```text
Server=host.docker.internal,1433;Database=qalam_staging;User Id=qalam_staging_user;Password=Qalam@2026;Encrypt=True;TrustServerCertificate=True;MultipleActiveResultSets=True;
Server=host.docker.internal,1433;Database=qalam_messaging_staging;User Id=qalam_staging_user;Password=Qalam@2026;Encrypt=True;TrustServerCertificate=True;MultipleActiveResultSets=True;
```

Production (`Password=Qalam@2026`, user `qalam_prod_user`, databases `qalam_prod` / `qalam_messaging_prod`):

```text
Server=host.docker.internal,1433;Database=qalam_prod;User Id=qalam_prod_user;Password=Qalam@2026;Encrypt=True;TrustServerCertificate=True;MultipleActiveResultSets=True;
Server=host.docker.internal,1433;Database=qalam_messaging_prod;User Id=qalam_prod_user;Password=Qalam@2026;Encrypt=True;TrustServerCertificate=True;MultipleActiveResultSets=True;
```

---

## 8. Backup directory + nightly cron

> **⚠️ Reality check — SQL now runs as a Docker container, not this native install.**
> On the live VPS, SQL Server runs as the **`mssql-emergency` container**; its data and backups
> live in a Docker volume at `/data/docker/volumes/mssql_emergency_data/_data` (inside the
> container that path is `/var/opt/mssql`). `/data` is a separate **40 GB** disk. The backup
> tooling below is written for that reality — it issues `BACKUP` to the live instance but runs
> `gzip`/prune on the **host volume path**. Do not assume the native `/var/opt/mssql/backups`.
> (Reconciling the container-vs-native split is a tracked follow-up; see
> [`../OPERATIONS_RUNBOOK.md`](../OPERATIONS_RUNBOOK.md).)
>
> **History:** a prior version of this script pruned `*.bak.gz` while the dumps on disk were
> plain `*.bak` (gzip was not landing on the volume), so retention deleted nothing, `/data`
> filled to 100 %, and SQL Server crash-looped with `PAL initialization failed. Error: 101`
> (truncated `.system/instance_id`). The script below prunes **both** `*.bak` and `*.bak.gz`.

The backup, offsite, and disk-alert scripts are version-controlled in
[`scripts/vps/`](../../scripts/vps/). Install them (run as root):

```sh
# Backup (nightly) — see config block at the top of the script; defaults match the live VPS.
sudo install -m 700 scripts/vps/mssql-backup.sh /usr/local/bin/qalam-mssql-backup.sh
echo '0 2 * * * root /usr/local/bin/qalam-mssql-backup.sh >> /var/log/qalam-mssql-backup.log 2>&1' \
  | sudo tee /etc/cron.d/qalam-mssql-backup
sudo chmod 644 /etc/cron.d/qalam-mssql-backup

# Offsite copy to Wasabi (daily, 02:30) — configure the rclone remote first (see script header).
sudo install -m 700 scripts/vps/mssql-offsite.sh /usr/local/bin/qalam-mssql-offsite.sh
echo '30 2 * * * root /usr/local/bin/qalam-mssql-offsite.sh >> /var/log/qalam-offsite.log 2>&1' \
  | sudo tee /etc/cron.d/qalam-mssql-offsite
sudo chmod 644 /etc/cron.d/qalam-mssql-offsite

# Disk-usage alert (every 15 min) — set QALAM_ALERT_EMAIL or QALAM_ALERT_WEBHOOK.
sudo install -m 700 scripts/vps/disk-alert.sh /usr/local/bin/qalam-disk-alert.sh
echo '*/15 * * * * root QALAM_ALERT_EMAIL=ops@qalam.net.sa /usr/local/bin/qalam-disk-alert.sh' \
  | sudo tee /etc/cron.d/qalam-disk-alert
sudo chmod 644 /etc/cron.d/qalam-disk-alert
```

If a one-off retention cron (`/etc/cron.daily/mssql-backup-retention`) was added during an
incident, remove it so only `/etc/cron.d/qalam-mssql-backup` governs retention:

```sh
sudo rm -f /etc/cron.daily/mssql-backup-retention
```

Run the backup once manually to confirm:

```sh
sudo /usr/local/bin/qalam-mssql-backup.sh
ls -lh /data/docker/volumes/mssql_emergency_data/_data/backups/
# Expect .bak.gz files; anything older than 14 days (both .bak and .bak.gz) is pruned.
```

---

## 9. Verification checklist

- [ ] `systemctl status mssql-server` → active.
- [ ] `ss -tlnp | grep 1433` → bound to `0.0.0.0:1433` (containers reach via `host.docker.internal`).
- [ ] `sudo ufw status verbose | grep 1433` → no rule (external access blocked at the firewall layer).
- [ ] From a remote host: `nc -zv <vps-ip> 1433` → connection refused (UFW does its job).
- [ ] `sqlcmd -S 127.0.0.1 -U qalam_staging_user -P ... -d qalam_staging -C -Q "SELECT 1"` returns `1`.
- [ ] Same with `qalam_prod_user` / `qalam_prod`.
- [ ] Cross-env access denied (error 916).
- [ ] From a container: `docker exec <any-container> nc -zv host.docker.internal 1433` succeeds.
- [ ] `/data/docker/volumes/mssql_emergency_data/_data/backups/` contains four `.bak.gz` files after running the backup script.
- [ ] `/etc/cron.d/qalam-mssql-backup`, `qalam-mssql-offsite`, and `qalam-disk-alert` exist with mode 644.
- [ ] `rclone ls wasabi:qalam-db-backups | tail` shows last night's `.bak.gz` (offsite working).

When all boxes are checked, follow **[`02-after-sql-bootstrap.md`](./02-after-sql-bootstrap.md)** for the numbered steps (verify SQL → staging Docker → Nginx → HTTPS). Long-form detail: [`03-staging-setup.md`](./03-staging-setup.md).

Index: [`README.md`](./README.md)
