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
* `MSM_JWT_SIGNING_KEY`: Random secret key of **at least 32 bytes** (generate via PowerShell):
  ```powershell
  [Convert]::ToBase64String((1..48 | ForEach-Object { Get-Random -Maximum 256 }))
  ```
* `MSM_WEBHOOK_SECRET`: Azure DevOps Service Hook verification secret (optional but recommended)
* `MSM_PUBLIC_URL`: Public browser URL (e.g., `https://msm.company.com` or `http://localhost:8080`)

> [!IMPORTANT]
> In `Production`, `MSM.UI` **fails fast** on startup if the default development key (`MSM_DEV_ONLY_...`) is used or if `JwtSigningKey` is shorter than 32 bytes. `SeedDefaultAdmin` is also disabled—no demo data or default admin account is created.

### 1.2. Build and Start Services

```powershell
docker compose -f docker-compose.prod.yml up -d --build
```

This command:
1. Starts `pgvector/pgvector:pg17` (PostgreSQL 17 + `pgvector`) and `redis:7-alpine` containers and waits for health checks.
2. Uses the multi-stage `Dockerfile` to build the `MSM.WEB` Vite SPA and package it inside the `MSM.UI` .NET 10 API container.
3. On first startup, `Msm__AutoMigrate=true` automatically applies EF Core migrations to PostgreSQL (`vector` extension + tables).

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

**Recommended for a public address:** set the administrator before the first start, so no visitor can become Admin first. Add these settings to the API and restart it:

| Name | Value |
|---|---|
| `Msm__SeedDefaultAdmin` | `true` |
| `Msm__DefaultAdminEmail` | Your email |
| `Msm__DefaultAdminPassword` | A random password of at least 12 characters |

Sign in, change the password under your profile, then remove the three settings. If the email is already registered without the Admin role, the restart makes it Admin with this password and signs out its old sessions and tokens.

Without these settings:

1. Navigate to `http://localhost:8080` (or your domain) in your browser.
2. Open the **Sign Up (Register)** screen and register with your real email address and a strong password.
3. The **first user registered when the database has `0` users automatically receives the `Admin` role**; subsequent team members register as `Developer`. This account is the Super Admin: it manages users and the platform and sees no project pages (see [Roles](architecture.md#roles)).
4. Sign up with a second account for your own project work, open the **Projects & Team** tab, create a workspace matching your repository name (`RepositoryName`), and invite teammates using the invite code (`MSM-XXXX-XXXX`) or by email.

---

## 4. HTTPS Reverse Proxy (Production Server / Domain)

The `msm-app` container serves HTTP on port `8080` and honors `X-Forwarded-For` / `X-Forwarded-Proto` headers behind a reverse proxy when `Msm__TrustForwardedHeaders=true`.

### Caddy Example (Automatic Let's Encrypt HTTPS)

```caddy
msm.company.com {
    reverse_proxy msm-app:8080
}
```

### Nginx Example (Including SignalR WebSockets)

```nginx
server {
    listen 443 ssl http2;
    server_name msm.company.com;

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

1. Add `artifacts/msm-cli/msm.exe` (or the published macOS/Linux `msm` binary) to `PATH`.
2. Sign in with the browser, connect the project, and configure the AI tools in one command:

```powershell
msm setup --ide all --repo C:\projects\CompanyRepo --server https://msm.company.com
```

Supported IDE flags: `--ide antigravity`, `--ide cursor`, `--ide claude`, `--ide codex`, `--ide opencode`, `--ide all`.

---

## 6. Azure DevOps Integration (Read-Only)

* **Real-Time Webhook:** In Azure DevOps → *Project Settings > Service hooks > Web Hooks*, send `Code pushed`, `Pull request created`, and `Pull request updated` events to `https://msm.company.com/api/webhooks/azure-devops`. Add the header `X-MSM-Webhook-Secret: <MSM_WEBHOOK_SECRET>`.
* **History & PR Sync:** In the project card's **Connect Azure DevOps** section, save your `Organization URL`, `Project`, `Repository`, and a read-only (*Code: Read*) PAT, then click **Sync Now**.

---

## 7. PostgreSQL Backup & Restore

```powershell
# Backup
docker exec msm-postgres-prod pg_dump -U msm -d msm -F c -f /tmp/msm_backup.dump
docker cp msm-postgres-prod:/tmp/msm_backup.dump .\msm_backup.dump

# Restore
docker cp .\msm_backup.dump msm-postgres-prod:/tmp/msm_backup.dump
docker exec msm-postgres-prod pg_restore -U msm -d msm --clean --if-exists /tmp/msm_backup.dump
```

---

## 8. Windows Hosting (IIS)

Redis is not needed: with one server the app keeps live activity in memory. It starts empty after a restart; accounts, projects and plans are in PostgreSQL.

1. Build the package. This creates `artifacts/iis.zip`:

   ```powershell
   powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\publish-iis.ps1
   ```

2. In the hosting control panel, create a .NET 10 website and a PostgreSQL database that has the `vector` (pgvector) extension available.
3. Add these environment variables to the website. Never put them in a file in the package. Put the name and the value in separate fields, without spaces, quotes, `=` or `:` in the name, and with **two** underscores:

   | Name | Value |
   |---|---|
   | `ConnectionStrings__Postgres` | `Host=...;Port=5432;Database=...;Username=...;Password=...` (a `postgres://` link does not work) |
   | `Msm__JwtSigningKey` | A random secret of at least 32 characters. Changing it later signs everyone out and breaks stored 2FA and Azure DevOps secrets, and makes older chat messages and task notes unreadable |
   | `Msm__AutoMigrate` | `true` (creates and updates the tables at startup) |
   | `Msm__ActivityRetentionHours` | Optional: how long commits, pull requests, and task claims are kept. Default `24`; `0` keeps them forever. A Super Admin can change it under **System Admin**, and that value then wins |
   | `Msm__PublicUrl` | The site address, e.g. `https://msm.example.com` |
   | `Msm__WebhookSecret` | Optional: a random secret, only for Azure DevOps service hooks. Everything else works without it |
   | `Msm__ForceHttpsRedirection` | `true`, but only after HTTPS works |

4. Upload the contents of `iis.zip` to the website folder and restart the website. Or use **Publish** in Visual Studio with the host's publish profile; it builds and sends the same files. Either way, the tray apps of your team then offer the new version by themselves, within a week by default. **Updates > Check Now** in the tray menu gets it at once.
5. Turn on HTTPS **before anyone signs in**. Some hosts only turn it on when you ask their support.
6. Open `/health/ready`, then sign in with the administrator from section 3. Without one, **the first account to sign up becomes Admin**.

If the site shows `HTTP Error 500.30`, the app stopped while starting. Usual causes: `Msm__JwtSigningKey` is missing or too short, `Msm__DefaultAdminPassword` has fewer than 12 characters, `Msm__AutoMigrate` is not `true` after an update that changes the tables, the connection string is wrong, or the database has no `vector` extension. The browser then reports a CORS error, because a stopped app sends no headers. The hosting error log names the cause.

Password reset needs an external mail service (`Smtp__Host`, `Smtp__Port`, `Smtp__Username`, `Smtp__Password`, `Smtp__FromAddress`). Without it, the reset page says that email is not configured.

If removing a member or saving Azure DevOps settings returns `405`, the host has the IIS WebDAV module turned on; ask its support to turn it off for the site.

---

## 9. Website on Vercel, API on Another Host

By default the API also serves the website, and nothing here is needed. To host the website on Vercel instead:

1. In Vercel, import the repository and set **Root Directory** to `MSM.WEB`. `vercel.json` holds the rest.
2. Add one environment variable in Vercel, then deploy:

   | Name | Value |
   |---|---|
   | `VITE_API_URL` | The API address, e.g. `https://msm-api.example.com` |

   It is built into the website and public, so never put a secret in it. Deploy again after you change it.
3. On the API host, allow the website and restart the API:

   | Name | Value |
   |---|---|
   | `Msm__AllowedOrigins__0` | The website address, e.g. `https://msm.vercel.app` |
   | `Msm__WebsiteUrl` | The same website address. Visitors who open the API address are sent there, so only one website is in use |

Keep `Msm__PublicUrl` set to the **API** address: `msm`, the tray app, and the installer connect there. Preview deployments have other addresses, so the API refuses them unless you add each one as `Msm__AllowedOrigins__1` and so on.
