# 🚀 MyScrumMaster (MSM) — Production Deployment Guide

This guide covers all steps required to deploy the **MyScrumMaster (MSM)** platform in production with Docker Compose (PostgreSQL + `pgvector`, Redis, .NET 10 API, SignalR Hub, and the React Web Dashboard packaged in a single app container).

> [!NOTE]
> **Read-Only Git Safety:** MSM monitors your local Git repository strictly in **read-only** mode via the `msm` CLI (`git status --porcelain=v2`, `git diff --numstat`, hunk symbol headers). It never executes `git commit`, `git push`, `checkout`, or file writes, and never uploads source code contents. The **Projects** section in the Dashboard groups team access and plan boards for your existing repositories without creating Git repos.

---

## 1. Quick Start (One-Command Production Stack)

Prerequisites: **Docker Desktop** (or Docker Engine + Compose v2 on Linux) must be running.

### 1.1. Prepare Environment Variables

Copy the template file:

```powershell
Copy-Item .env.example .env
```

Open `.env` and replace at least the following values with strong secrets:

* `POSTGRES_PASSWORD`: Strong database password
* `BRAIN_JWT_SIGNING_KEY`: Random secret key of **at least 32 bytes** (generate via PowerShell):
  ```powershell
  [Convert]::ToBase64String((1..48 | ForEach-Object { Get-Random -Maximum 256 }))
  ```
* `BRAIN_WEBHOOK_SECRET`: Azure DevOps Service Hook verification secret (optional but recommended)
* `BRAIN_PUBLIC_URL`: Public browser URL (e.g., `https://brain.company.com` or `http://localhost:8080`)

> [!IMPORTANT]
> In `Production`, `MSM.UI` **fails fast** on startup if the default development key (`MSM_DEV_ONLY_...`) is used or if `JwtSigningKey` is shorter than 32 bytes. `SeedDefaultAdmin` is also disabled—no demo data or default admin account is created.

### 1.2. Build and Start Services

```powershell
docker compose -f docker-compose.prod.yml up -d --build
```

This command:
1. Starts `pgvector/pgvector:pg17` (PostgreSQL 17 + `pgvector`) and `redis:7-alpine` containers and waits for health checks.
2. Uses the multi-stage `Dockerfile` to build the `MSM.WEB` Vite SPA and package it inside the `MSM.UI` .NET 10 API container.
3. On first startup, `Brain__AutoMigrate=true` automatically applies EF Core migrations to PostgreSQL (`vector` extension + tables).

### 1.3. Running with an External Managed PostgreSQL (`databaseasp.net`, Neon, RDS, etc.)

If your database is hosted externally, define `POSTGRES_CONNECTION_STRING` in `.env` and launch only `msm-app` + `redis` without a local Postgres container:

```powershell
docker compose -f docker-compose.external-db.yml up -d --build
```

---

## 2. Health Checks

* **Liveness (Is the API running?):**
  `GET http://localhost:8080/health`
* **Readiness (Is PostgreSQL reachable?):**
  `GET http://localhost:8080/health/ready` (returns `503 Service Unavailable` if the database is unreachable)

---

## 3. Creating the Initial Admin Account

For security, Production does not seed a default `admin@msm.local` user:

1. Navigate to `http://localhost:8080` (or your domain) in your browser.
2. Open the **Sign Up (Register)** screen and register with your real email address and a strong password.
3. The **first user registered when the database has `0` users automatically receives the `Admin` role**; subsequent team members register as `Developer`.
4. Open the **Projects & Team** tab, create a workspace matching your repository name (`RepositoryName`), and invite teammates using the invite code (`MSM-XXXX-XXXX`) or by email.

---

## 4. HTTPS Reverse Proxy (Production Server / Domain)

The `msm-app` container serves HTTP on port `8080` and honors `X-Forwarded-For` / `X-Forwarded-Proto` headers behind a reverse proxy when `Brain__TrustForwardedHeaders=true`.

### Caddy Example (Automatic Let's Encrypt HTTPS)

```caddy
brain.company.com {
    reverse_proxy msm-app:8080
}
```

### Nginx Example (Including SignalR WebSockets)

```nginx
server {
    listen 443 ssl http2;
    server_name brain.company.com;

    # ssl_certificate ...;
    # ssl_certificate_key ...;

    location / {
        proxy_pass http://127.0.0.1:8080;
        proxy_http_version 1.1;
        proxy_set_header Upgrade $http_upgrade;
        proxy_set_header Connection $http_connection;
        proxy_set_header Host $host;
        proxy_set_header X-Forwarded-For $proxy_add_x_forwarded_for;
        proxy_set_header X-Forwarded-Proto $scheme;
    }
}
```

---

## 5. Deploying CLI & MCP to Developer Machines

Once the central server is running, each developer completes a one-time setup:

1. Generate a personal access token (`msm_pat_...`) from Dashboard → **CLI & Tokens (PAT)**.
2. Add `artifacts/msm-cli/msm.exe` (or the published macOS/Linux `msm` binary) to `PATH`.
3. Authenticate with the central server and auto-configure your IDE in one command:

```powershell
msm login --server https://brain.company.com --token msm_pat_...
msm setup --ide all --repo C:\projects\CompanyRepo
```

Supported IDE flags: `--ide antigravity`, `--ide cursor`, `--ide claude`, `--ide codex`, `--ide opencode`, `--ide all`.

---

## 6. Azure DevOps Integration (Read-Only)

* **Real-Time Webhook:** In Azure DevOps → *Project Settings > Service hooks > Web Hooks*, send `Code pushed`, `Pull request created`, and `Pull request updated` events to `https://brain.company.com/api/webhooks/azure-devops`. Add the header `X-MSM-Webhook-Secret: <BRAIN_WEBHOOK_SECRET>`.
* **History & PR Sync:** In the project card's **Connect Azure DevOps** section, save your `Organization URL`, `Project`, `Repository`, and a read-only (*Code: Read*) PAT, then click **Sync Now**.

---

## 7. PostgreSQL Backup & Restore

```powershell
# Backup
docker exec msm-postgres-prod pg_dump -U msm -d msm_brain -F c -f /tmp/msm_backup.dump
docker cp msm-postgres-prod:/tmp/msm_backup.dump .\msm_backup.dump

# Restore
docker cp .\msm_backup.dump msm-postgres-prod:/tmp/msm_backup.dump
docker exec msm-postgres-prod pg_restore -U msm -d msm_brain --clean --if-exists /tmp/msm_backup.dump
```
