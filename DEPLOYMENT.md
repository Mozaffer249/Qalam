# Deployment

One git clone on the VPS (e.g. `/opt/qalam-backend/Qalam`). **Staging** and **production** are separate Compose projects (different env files, project names, and ports).

| | Staging | Production |
|---|---------|------------|
| Compose file | `docker-compose.staging.yml` | `docker-compose.prod.yml` |
| Env file | `.env.staging` | `.env.prod` |
| Project name | `qalam-staging` | `qalam-prod` |
| Public URL | `https://api-staging.qalam.net.sa` | `https://api.qalam.net.sa` |
| API on host | `127.0.0.1:8081` | `127.0.0.1:8080` |
| Migrations | Auto (`MIGRATE_ON_STARTUP=true`) | Manual (`MIGRATE_ON_STARTUP=false`) |

---

## First-time setup (new VPS)

Follow **in order** — details in [`docs/deployment/`](./docs/deployment/README.md):

| Step | Guide |
|------|--------|
| 1 | [`01-sql-server-install.md`](./docs/deployment/01-sql-server-install.md) — SQL Server, backups |
| — | [`sql-bootstrap-qalam.sql`](./docs/deployment/sql-bootstrap-qalam.sql) — four DBs + logins |
| 2 | [`02-after-sql-bootstrap.md`](./docs/deployment/02-after-sql-bootstrap.md) — SQL → Docker → HTTPS |
| 3 | [`03-staging-setup.md`](./docs/deployment/03-staging-setup.md) — staging stack + Nginx |
| 4 | [`04-production-setup.md`](./docs/deployment/04-production-setup.md) — production stack + Nginx |
| 5 | [`05-nginx-subdomains.md`](./docs/deployment/05-nginx-subdomains.md) — frontend vhosts |
| — | [`09-student-frontend-web.md`](./docs/deployment/09-student-frontend-web.md) — student Flutter web (`student(-staging).qalam.net.sa`) |

Before first build:

```sh
cd /opt/qalam-backend/Qalam
git clone <repo-url> .   # or git pull if already cloned

cp .env.staging.example .env.staging && chmod 600 .env.staging
# Fill DB, JWT, RABBITMQ, EMAIL_*, CORS, etc.

df -h /   # need free space (see “Disk space” below)
```

### First build — staging

```sh
cd /opt/qalam-backend/Qalam
docker compose -f docker-compose.staging.yml -p qalam-staging --env-file .env.staging up -d --build
```

Watch until seeding finishes:

```sh
docker compose -p qalam-staging logs -f qalam-api
# Expect: Database migrations applied successfully / Database seeding completed successfully!

docker compose -p qalam-staging ps
curl -s http://127.0.0.1:8081/health
```

Then configure Nginx + TLS per [`03-staging-setup.md`](./docs/deployment/03-staging-setup.md).

### First build — production

Configure `.env.prod` first (`cp .env.prod.example .env.prod`). Production does **not** auto-migrate by default — see [`04-production-setup.md`](./docs/deployment/04-production-setup.md) for the first-boot migration gate (`MIGRATE_ON_STARTUP` / `SEED_DEFAULT_ADMIN`).

```sh
cd /opt/qalam-backend/Qalam
docker compose -f docker-compose.prod.yml -p qalam-prod --env-file .env.prod up -d --build
docker compose -p qalam-prod logs -f qalam-api
curl -s http://127.0.0.1:8080/health
```

Validate on staging before touching production.

---

## Updates (after code changes)

Always **staging first**, then production.

### 1. Free disk if needed

```sh
df -h /
docker system df
docker builder prune -af
docker system prune -af
```

If `/` is **100% full**, `git pull` and `--build` will fail. Common cause: **`/var/log/syslog.1`** (Docker + UFW spam). Run once:

```sh
sudo rm -f /var/log/syslog.1
sudo bash scripts/vps/setup-logging-limits.sh
```

See [`docs/deployment/07-vps-logging-limits.md`](./docs/deployment/07-vps-logging-limits.md).

### 2. Pull latest code

```sh
cd /opt/qalam-backend/Qalam
git fetch origin
git checkout main          # or: git fetch --tags && git checkout v0.x.x
git pull
```

### 3. Rebuild and restart

| Command | When |
|---------|------|
| `up -d --build` | **After `git pull`** — rebuilds images from Dockerfile, then starts containers |
| `up -d` | Config/env only, or image already current — **does not** rebuild code changes |
| `up -d` (no `--build`) | Old image may still run (Scalar, auth, email fixes won’t appear) |

**Staging (typical release):**

```sh
docker compose -f docker-compose.staging.yml -p qalam-staging --env-file .env.staging up -d --build
docker compose -p qalam-staging logs -f qalam-api messaging-api
```

**Production** (after staging is green):

```sh
# Apply DB migrations manually if the release includes new migrations — see OPERATIONS_RUNBOOK §1
docker compose -f docker-compose.prod.yml -p qalam-prod --env-file .env.prod build qalam-api
# … run migration one-off if needed …
docker compose -f docker-compose.prod.yml -p qalam-prod --env-file .env.prod up -d --build
docker compose -p qalam-prod logs -f qalam-api messaging-api
```

Restart one service only (no rebuild):

```sh
docker compose -p qalam-staging restart qalam-api
docker compose -p qalam-prod restart messaging-api
```

### 4. Smoke test

```sh
# Staging
curl -s https://api-staging.qalam.net.sa/Api/V1/Authentication/Config | head -c 200
curl -sI https://api-staging.qalam.net.sa/scalar/v1

# Production
curl -s https://api.qalam.net.sa/health
```

OpenAPI (confirms deployed API version):

```sh
curl -s https://api-staging.qalam.net.sa/swagger/v1/swagger.json | grep -i "Authentication Config"
```

### 5. Prune after deploy (optional)

```sh
docker system prune -f
df -h /
```

---

## Env files (messaging / email)

SMTP and object storage env vars are wired on **messaging-api** (uploads) and **qalam-api** (public URL precompute). See `.env.example`. Switch providers with `STORAGE_PROVIDER=alibaba|wasabi`. After changing `EMAIL_*`, `OSS_*`, `WASABI_*`, or `STORAGE_PROVIDER`:

```sh
docker compose -f docker-compose.staging.yml -p qalam-staging --env-file .env.staging up -d --build messaging-api qalam-api
```

Main API (`qalam-api`) queues email to RabbitMQ; it does not need SMTP credentials when using the default **Queued** strategy.

---

## Apple IAP cutover (production)

Required when turning the iOS Student app's in-app purchase flow on in production.

### 1. Fill `.env.prod` IAP block

Boot guard in `Qalam.Service/ModuleServiceDependencies.cs` refuses to start if `UseSandbox=false` **and** `TrustIntentTokenInSandbox=true`. Keep both at the values below.

```sh
AppleIapSettings__Enabled=true
AppleIapSettings__WebhookEnabled=true
AppleIapSettings__UseSandbox=false              # production = live App Store
AppleIapSettings__TrustIntentTokenInSandbox=false

AppleIapSettings__BundleId=com.qalam.sa
AppleIapSettings__IssuerId=<from App Store Connect → Users & Access → Integrations → In-App Purchase>
AppleIapSettings__KeyId=<same>
AppleIapSettings__PrivateKeyPem=<.p8 contents, header/footer kept, newlines escaped as \n on one line>

# openssl rand -base64 32
AppleIapSettings__TokenSigningSecret=

AppleIapSettings__TiersRaw=10,15,20,25,30,40,45,50,60,70,75,80,90,100,105,115,125,135,150,175,200,225,250,300,400,500
AppleIapSettings__ProductIdPrefix=com.qalam.sa.session.tier_
```

### 2. App Store Connect

- Create one **consumable** IAP product per tier in `TiersRaw`, named `com.qalam.sa.session.tier_<N>` (`tier_10`, `tier_15`, …, `tier_500`). Template in [student app docs/IOS_IAP_PRODUCTS.md](https://github.com/ahmedhantop/qalam/blob/main/docs/IOS_IAP_PRODUCTS.md).
- **App Store Server Notifications V2** → Production URL:
  ```
  https://api.qalam.net.sa/Api/V1/Payments/Webhooks/AppleIap
  ```
- Attach every tier product to the submission binary before resubmitting.

### 3. Deploy and verify

```sh
# Config render (catches missing env vars without starting anything)
docker compose -f docker-compose.prod.yml -p qalam-prod --env-file .env.prod config >/dev/null

# Boot guard sanity check: a .env.prod with UseSandbox=false + TrustIntentTokenInSandbox=true
# MUST make qalam-api exit on startup.

docker compose -f docker-compose.prod.yml -p qalam-prod --env-file .env.prod up -d --build qalam-api
docker compose -p qalam-prod logs --tail 100 qalam-api | grep -iE 'AppleIap|iap'
curl -s https://api.qalam.net.sa/Api/V1/Authentication/Config | head -c 200
```

Any purchase quote rounds up to the next tier; the `ConfirmIapPayment` handler credits the delta to the student wallet with `ReasonCode=IAP_TIER_OVERPAY`.

---

## Related docs

| Doc | Purpose |
|-----|---------|
| [`docs/OPERATIONS_RUNBOOK.md`](./docs/OPERATIONS_RUNBOOK.md) | Migrations, backups, restore, lifecycle |
| [`docs/deployment/README.md`](./docs/deployment/README.md) | Full VPS setup index |
| [`docs/Auth-Config-Frontend.md`](./docs/Auth-Config-Frontend.md) | Auth config + email OTP flow |
| [`DOCKER_README.md`](./DOCKER_README.md) | Local Docker dev |