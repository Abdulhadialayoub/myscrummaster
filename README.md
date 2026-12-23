# 🧠 MyScrumMaster (MSM) — AI Team Project Brain

[![CI](https://github.com/Abdulhadialayoub/myscrummaster/actions/workflows/ci.yml/badge.svg)](https://github.com/Abdulhadialayoub/myscrummaster/actions/workflows/ci.yml)
![.NET 10](https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet&logoColor=white)
![React 19](https://img.shields.io/badge/React-19-61DAFB?logo=react&logoColor=09090B)
![MCP stdio](https://img.shields.io/badge/MCP-stdio-10B981)
[![License: MIT](https://img.shields.io/badge/License-MIT-F4F4F5.svg)](LICENSE)

> **"Instead of rewriting the same code, build on top of your teammate's work."**  
> A **live project awareness, duplicate-work prevention, and smart context orchestration** platform for software teams using AI coding agents (Antigravity, Cursor, Claude, Codex).

## ⚡ 30-Second Quick Start (Zero-Infra InMemory Mode)

Try the full API + Live Radar Dashboard locally with **zero database setup** — `MSM.UI` runs out of the box in-memory when Postgres/Redis connection strings are left empty:

```bash
# Terminal 1 — Central .NET 10 API & SignalR Hub (http://localhost:5126)
dotnet run --project MSM.UI

# Terminal 2 — React 19 Web Dashboard (http://localhost:5173)
cd MSM.WEB && npm install && npm run dev

# Optional — Start PostgreSQL (pgvector) & Redis with Docker Compose
docker compose up --build
```

Open `http://localhost:5173`, register the first account (auto-promoted to `Admin`), and explore Live Team Radar, Project Plans, and PAT generation. See [Section 9](#9-setup--getting-started) for CLI/MCP setup and production deployment.

---

## 📑 Table of Contents
- [1. Vision & Purpose](#1-vision--purpose)
- [2. Core Problems Solved](#2-core-problems-solved)
- [3. System Architecture (Hybrid Model)](#3-system-architecture-hybrid-model)
- [4. Core Modules & Technical Decisions](#4-core-modules--technical-decisions)
- [5. End-to-End Workflow Scenario](#5-end-to-end-workflow-scenario)
- [6. AI Context System & Token Optimization](#6-ai-context-system--token-optimization)
- [7. Tech Stack & Solution Structure](#7-tech-stack--solution-structure)
- [8. Data Models & MCP Contract](#8-data-models--mcp-contract)
- [9. Setup & Getting Started](#9-setup--getting-started)
- [10. Development Roadmap](#10-development-roadmap)

---

## 1. Vision & Purpose

In modern software teams, every developer actively uses an AI coding agent (Cursor, Antigravity, Claude, Codex, etc.). However, these agents operate in isolation from one another.

**MyScrumMaster (MSM) — AI Team Project Brain** unifies your entire team's active work, local file edits, branch activity, and Azure DevOps history into a single **live knowledge layer**.

Core principle:
> **Prevent two developers or two AI agents from independently building the same feature from scratch before code is ever pushed—and help them build on top of existing work.**

---

## 2. Core Problems Solved

| Problem | Traditional AI Agent Workflow | MSM Project Brain Solution |
| :--- | :--- | :--- |
| **Duplicate Work** | Developer A and Developer B simultaneously build authentication or order cancellation from scratch. | Before coding, the AI queries active work and claimed intent via `msm_check_overlap` and `msm_claim_task`. |
| **Late-Discovered Conflicts** | Conflicts only surface when opening a PR or during merge. | The conflict radar triggers the moment local files are saved (while still uncommitted). |
| **Stale Alerts (Alert Fatigue)** | Files left open days ago continuously trigger false-positive conflicts. | Heartbeat sessions are classified as `Active`, `Idle`, and `Stale`; stale records never emit blocking alerts. |
| **Context Blindness** | Agents cannot see what other developers are building on their branches or in open PRs. | Project Brain serves relevant branches, active tasks, and recent commit/PR summaries as dynamic context. |
| **Wasted Token Usage** | Entire repositories or unrelated files are stuffed into the LLM context. | Only task-relevant team activity, file relationships, and recent events are filtered and delivered. |

---

## 3. System Architecture (Hybrid Model)

The platform uses a **"Lightweight Local CLI/Watcher + Central .NET 10 Backend (`MSM.UI`) + MCP `stdio` Integration"** hybrid architecture:

```text
┌──────────────────────────────────────────────────────────────────────────────┐
│                 CENTRAL SERVER: MY SCRUM MASTER (.NET 10)                    │
│                                                                              │
│  [Azure DevOps Service Hooks]             [SignalR Hub & REST API (MSM.UI)]  │
│   ├── git.push                             ├── Live Developer State          │
│   └── git.pullrequest.created/updated      ├── Overlap & Claim Engine        │
│                 │                          └── Context Retrieval             │
│                 └───────────────┬─────────────────────┘                      │
│                                 ▼                                            │
│                 ┌───────────────────────────────┐                            │
│                 │   Project Knowledge Store     │                            │
│                 │  • Redis (Live State / TTL)   │                            │
│                 │  • PostgreSQL + pgvector      │                            │
│                 │    (Persistent History/Vec)   │                            │
│                 └───────────────────────────────┘                            │
└─────────────────────────────────▲────────────────────────────────────────────┘
                                  │ (HTTPS + PAT / SignalR)
            ┌─────────────────────┴─────────────────────┐
            ▼                                           ▼
┌───────────────────────┐                   ┌───────────────────────┐
│     DEVELOPER A       │                   │     DEVELOPER B       │
│  [MSM.CLI (msm)]      │                   │  [MSM.CLI (msm)]      │
│   • .git/HEAD Watcher │                   │   • .git/HEAD Watcher │
│   • FileSystemWatcher │                   │   • FileSystemWatcher │
│   • git status v2     │                   │   • git status v2     │
│   • Local MCP Server  │                   │   • Local MCP Server  │
│           ▲           │                   │           ▲           │
│           │ (stdio)   │                   │           │ (stdio)   │
│    [Antigravity]      │                   │       [Cursor]        │
└───────────────────────┘                   └───────────────────────┘
```

> 📊 **End-to-end sequence diagram:** [docs/msm-sequence.md](docs/msm-sequence.md) — Mermaid diagram renders automatically on GitHub. Editable Excalidraw scene: [docs/msm-sequence.excalidraw](docs/msm-sequence.excalidraw) (excalidraw.com → **File → Open**).

---

## 4. Core Modules & Technical Decisions

### 4.1. Real-Time Developer Tracking (`MSM.CLI` — `msm`)
* **`.git/HEAD` + `git status --porcelain=v2 --branch`:** Uses the system `git` CLI and `.git/HEAD` directly instead of native `LibGit2Sharp`. This approach is **Native AOT compatible**, automatically respects `.gitignore` rules (filtering out `bin/`, `obj/`, `node_modules/`), and accurately reports staged, unstaged, and untracked states.
* **Debounced `FileSystemWatcher`:** Local file changes are debounced for 3 seconds and sent with periodic keep-alives to the central server.
* **Stale Data Protection (`Active` / `Idle` / `Stale`):**
  * `Active`: Heartbeat received within the last 15 minutes.
  * `Idle`: Between 15 minutes and 4 hours since last heartbeat.
  * `Stale`: Older than 4 hours (informational only, never triggers high-severity conflicts; evicted after 24 hours).
* **Privacy-First Code Metadata (`+added / -deleted` + Symbol Names):** Source code contents are never sent to the server; `MSM.CLI` only reports `git diff --numstat` line counts and touched method/class headers parsed from `@@ ... @@` diff hunks (e.g. `LoginAsync()`, `RefreshTokenAsync()`).

### 4.2. Azure DevOps Integration (Webhook + REST Sync)
* **Service Hooks (`/api/webhooks/azure-devops`):** Listens in real time for `git.push`, `git.pullrequest.created`, and `git.pullrequest.updated` events.
* **Per-Project REST Sync (`/api/projects/{id}/devops-config` & `devops-sync`):** Pull recent commits and Pull Requests in one click from the Dashboard (**Connect Azure DevOps** / **Sync Now**), with direct Azure DevOps diff and PR links on every card.
* **Security:** When `Brain:WebhookSecret` is configured, validates the `X-MSM-Webhook-Secret` header or Azure DevOps Basic Auth password using constant-time comparison.
* **Developer Mapping:** Maps webhook payload fields (`pushedBy.uniqueName` / `createdBy.uniqueName`) to local developer sessions.

### 4.3. Security & Authentication (JWT + Personal PAT + RBAC)
* **Web Dashboard (JWT):** `/api/auth/register` and `/api/auth/login` issue HS256-signed JWTs; the first registered user receives the `Admin` role and subsequent users receive `Developer` (optional dev-only `admin@msm.local` seed when `Brain:DefaultAdminPassword` is set in User Secrets).
* **CLI & MCP (Personal PAT):** Generate `msm_pat_...` tokens from the Dashboard **CLI & Tokens (PAT)** tab or `/api/auth/tokens`. Only the **`SHA-256` hash** is stored in the database; the raw token is shown once upon creation.
* **Anti-Spoofing:** When `/api/brain/*` endpoints authenticate via JWT or PAT, developer identity is extracted strictly from verified token claims rather than the request body.
* **SignalR & API Hardening:** `/hubs/project-brain` requires `[Authorize]`; `FluentValidation`, RFC 7807 `ProblemDetails` (`X-Correlation-Id`), constant-time webhook secret validation, `AllowedOrigins` CORS, and Rate Limiting are enforced.

### 4.4. AI Agent Integration (MCP `stdio` & Shared Project Plan)
* **8 Core MCP Tools** (results carry a `TEAM ALERT` when a teammate changes a file you are working on):
  1. `msm_start_task`: The one call to make before editing. Checks conflicts, announces the work, and moves the plan item to `In Progress`; stops when a teammate is on the same files.
  2. `msm_check_overlap`: Checks active file, branch, and task-intent overlaps plus domain synonym matches before writing code.
  3. `msm_claim_task`: Announces the developer's or agent's active task and target files before the first line is written.
  4. `msm_get_team_activity`: Lists developers actively working in a repository or specific branch.
  5. `msm_get_context`: Returns task-relevant active team work, open PRs, and recent commit summaries.
  6. `msm_get_plan`: Reads shared project plan items (`To Do`, `In Progress`, `In Review`, `Done`), acceptance criteria, and target files.
  7. `msm_sync_plan`: Sends headings and checklist lines from the repository's `plan.md` to the shared plan. Repeating it updates tasks without duplicating them.
  8. `msm_update_plan_item`: Updates a plan item's status, linked branch, and PR URL as the agent starts or completes work.
* **`plan.md` format:** `## Milestone: Login`, then `### Backend`, then `- [ ] [High] Login API`. Board progress is never moved backwards by a sync.
* **`.msm/repository`:** Commit this file (created by `msm init`). It holds the name MSM knows the project by, so renaming the Git remote does not detach it.
* **`msm init`:** Adds or refreshes an MSM section in `AGENTS.md` and `CLAUDE.md` (your own text stays) plus `.cursor/rules/msm.mdc` and `.agents/rules/msm.md`, so AI agents call `msm_start_task` before editing code.
* **`msm setup`:** Runs `init` and writes the project-level MCP config for Antigravity, Cursor, Claude Code, Codex, and OpenCode 2.x. It lists every change and asks first (`--yes` skips the question), backs up existing files to `~/.msm/backups`, and hides new config files through `.git/info/exclude`.
* **`mcp-serve`:** Runs an embedded background file watcher alongside the MCP server when launched by your IDE (disable with `--no-watch`). Keeps `stdout` strictly reserved for JSON-RPC 2.0 frames while writing diagnostics to `stderr`.

---

## 5. End-to-End Workflow Scenario

1. **Developer A (Abdulhadi)** starts editing `Services/AuthService.cs` on branch `feature/auth` (or claims the task via `msm_claim_task`). `MSM.CLI` immediately notifies the `MSM.UI` server.
2. **Developer B (Mehmet)** gives a prompt to their AI agent in Antigravity or Cursor:
   > *"Implement user sign-in and authentication service."*
3. **The AI Agent** calls `msm_check_overlap` via local MCP before writing any code.
4. **Project Brain** matches active files, branches, and domain synonyms (`sign-in` / `auth` / `authentication`):
   * **Status:** `InProgress`
   * **Developer:** Abdulhadi
   * **Branch:** `feature/auth`
   * **Matched Files:** `Services/AuthService.cs`
5. **The AI Agent** alerts the developer:
   > *"⚠️ The authentication module is already being developed by Abdulhadi on branch `feature/auth`. Let's build on top of the existing implementation instead of starting from scratch."*

---

## 6. AI Context System & Token Optimization

```text
Repository & Git History + Azure DevOps Events
                    ↓
   Active Team Work (Redis / ActiveWorkStore)
                    ↓
     Task-Scoped Scored & Filtered Context
                    ↓
           LLM / AI Coding Agent (MCP)
```

---

## 7. Tech Stack & Solution Structure

| Layer / Project | Technology | Responsibility |
| :--- | :--- | :--- |
| **`MSM.COMMON`** | .NET 10 Class Library | Shared DTOs, enums, error codes, and API/CLI contracts |
| **`MSM.DAL`** | EF Core 10 + `Npgsql` + `Pgvector` | PostgreSQL + `pgvector` persistence and zero-infra dev in-memory fallbacks |
| **`MSM.BL`** | .NET 10 Class Library | `OverlapEngine`, `ActiveWorkStore` (Memory/Redis), `ContextService`, `AzureDevOpsWebhookService` |
| **`MSM.UI`** | ASP.NET Core 10 + SignalR + OpenAPI | Central REST API, SignalR Hub (`/hubs/project-brain`), webhook receiver, SPA host |
| **`MSM.CLI`** | .NET 10 Console (`msm`) | Local Git/File watcher, `msm init`, `msm setup`, MCP `stdio` server |
| **`MSM.TRAY`** | .NET 10 WinForms (`msm-tray`) | Windows tray app: sign-in, watching several repositories, live conflict alerts, your open tasks, and AI tool setup |
| **`MSM.WEB`** | React 19 + TypeScript + Vite 6 + Tailwind v4 | Public landing/docs pages and authenticated Live Radar / Project Plan Dashboard |
| **`MSM.Tests`** | xUnit | Engine, store, webhook, Git parser, security, and MCP `stdio` tests |

---

## 8. Data Models & MCP Contract

### Local Watcher Heartbeat DTO (`MSM.COMMON`)

```csharp
public record DeveloperHeartbeatDto(
    string DeveloperEmail,
    string? DeveloperName,
    string RepositoryName,
    string ActiveBranch,
    List<ActiveFileDto> ModifiedFiles,
    DateTime TimestampUtc
);

public record ActiveFileDto(
    string RelativePath,
    DateTime LastModifiedUtc,
    bool IsStaged,
    string ChangeType = "modified"
);
```

### MCP Tool: `msm_check_overlap` Sample Response

```json
{
  "hasOverlap": true,
  "status": "InProgress",
  "matches": [
    {
      "developerEmail": "abdulhadi@company.com",
      "developerName": "Abdulhadi",
      "branch": "feature/auth",
      "activityStatus": "Active",
      "severity": "InProgress",
      "confidenceScore": 0.78,
      "matchedFiles": ["Services/AuthService.cs"],
      "activeTaskSummary": "JWT authentication and refresh token flow",
      "lastActivityUtc": "2026-12-08T17:45:00Z"
    }
  ],
  "recommendation": "Abdulhadi (abdulhadi@company.com) is currently working on a related module in branch 'feature/auth'. Build on the existing implementation or coordinate with the developer to avoid duplicate work."
}
```

---

## 9. Setup & Getting Started

### 1. Start Infrastructure (Optional — Local Dev Fallback Supported)

When `ConnectionStrings:Postgres` and `ConnectionStrings:Redis` are left empty, `MSM.UI` runs out of the box **in-memory with zero external infrastructure**. To run with persistent PostgreSQL (`pgvector`) and Redis:

```bash
# Set POSTGRES_PASSWORD in .env first (see .env.example)
docker compose up -d
```

Then store the connection strings in `.NET User Secrets`, never in a tracked file:

```bash
dotnet user-secrets set "ConnectionStrings:Postgres" "Host=localhost;Port=5432;Database=msm_brain;Username=msm;Password=<your-password>" --project MSM.UI
dotnet user-secrets set "ConnectionStrings:Redis" "localhost:6379" --project MSM.UI
```

### 2. Run the Central Server (`MSM.UI`)

```bash
dotnet run --project MSM.UI
```

* Health check: `GET http://localhost:5126/health`
* SignalR Hub: `/hubs/project-brain`
* OpenAPI (Development): `/openapi/v1.json`

### 3. Configure Azure DevOps Service Hooks

In your Azure DevOps project, navigate to **Project Settings > Service hooks > Create subscription**:

* **Service:** Web Hooks
* **Triggers:** `Code pushed`, `Pull request created`, `Pull request updated`
* **Target URL:** `https://<your-server-url>/api/webhooks/azure-devops`
* **Security:** Set `Brain:WebhookSecret` in the `X-MSM-Webhook-Secret` header or Basic Auth password field.

### 4. CLI & MCP Setup on Developer Machines (`MSM.CLI`)

```bash
# Sign in with a PAT generated from the Web Dashboard (~/.msm/config.json)
dotnet run --project MSM.CLI -- login --server http://localhost:5126 --token msm_pat_...

# Verify active token identity
dotnet run --project MSM.CLI -- whoami

# Initialize AI agent rules in a repository (.cursor/rules/msm.mdc & AGENTS.md)
dotnet run --project MSM.CLI -- init --repo .

# Run as a standalone read-only watcher:
dotnet run --project MSM.CLI -- watch --repo .

# Publish a self-contained single-file binary:
dotnet publish MSM.CLI -c Release -r win-x64 --self-contained
```

### 5. Web Dashboard (`MSM.WEB`) — Landing Page, Projects & Team Management

```bash
cd MSM.WEB
npm.cmd install
npm.cmd run dev
```

Open `http://localhost:5173` to explore the **Landing Page**, and sign in to access:
* **Live Team Radar:** Real-time active developers over SignalR, conflict radar alerts, and card details showing `+added / -deleted` line counts and touched symbols,
* **Projects & Team (`/api/projects`):** Create projects, invite teammates by email (`Active` / `Invited`), and join via `MSM-XXXX-XXXX` invite codes,
* **Project Plan (`/api/projects/{id}/plan`):** Shared Kanban board (`To Do` · `In Progress` · `In Review` · `Done`), Markdown checklist import, and AI Agent MCP sync,
* **Project Map:** The whole plan as milestones → sections → tasks with progress and who is working on each task now; filter to one section such as Backend,
* **Overlap & Tasks**, **Azure DevOps Feed** (Webhook + REST Sync + PR links), and **CLI & Tokens (PAT)** management.  
See [DESIGN_SYSTEM.md](DESIGN_SYSTEM.md) for visual language and **GSAP + Lenis + React Bits** animation standards.

### 6. AI Agent MCP Configuration

Run `msm setup --repo <path>` to write it for you. To do it by hand (Antigravity / Cursor / Claude format):

```json
{
  "mcpServers": {
    "msm": {
      "command": "msm",
      "args": ["mcp-serve", "--repo", "C:/your-projects/repo"]
    }
  }
}
```

### 7. Production Deployment

For a single-container `.NET 10 API + React SPA + PostgreSQL (pgvector) + Redis` production setup, security hardening, Reverse Proxy (Caddy/Nginx), and backup instructions, see **[DEPLOYMENT.md](DEPLOYMENT.md)** (for a one-week test with 2-3 developers, see [docs/trial.md](docs/trial.md)):

```powershell
Copy-Item .env.example .env
# Update POSTGRES_PASSWORD and BRAIN_JWT_SIGNING_KEY in .env
docker compose -f docker-compose.prod.yml up -d --build
```

---

## 10. Development Roadmap

### Phase 1: MVP (Core Coordination)
* [x] System architecture and solution layout (`MSM.COMMON`, `MSM.DAL`, `MSM.BL`, `MSM.UI`, `MSM.CLI`, `MSM.Tests`)
* [x] `.NET 10` central API (`MSM.UI`) and SignalR Hub (`/hubs/project-brain`)
* [x] Local Watcher CLI (`.git/HEAD` + `FileSystemWatcher` + `git status --porcelain=v2`)
* [x] Azure DevOps `git.push` & `pullrequest` webhook integration
* [x] Overlap & Claim engine + core MCP tools (`msm_check_overlap`, `msm_claim_task`, `msm_get_team_activity`, `msm_get_context`, `msm_get_plan`, `msm_update_plan_item`)

### Phase 2: Team Visibility & Semantic Intelligence
* [ ] Embedding generation + `pgvector` full semantic code/task matching
* [x] Web Dashboard (Live team radar, conflict highlights, and shared project plan)
* [ ] Automated architectural consistency checks on Pull Request creation

### Phase 3: Advanced Automation
* [ ] Automatic Handoff (transferring unfinished work with live context)
* [ ] Roslyn / Tree-sitter Code Dependency Graph and Impact Analysis
* [ ] Multi-project and isolated On-Premise deployment packaging

---

## 📄 Open Source & Community

- **License:** Released under the [MIT License](LICENSE).
- **Contributing:** See [CONTRIBUTING.md](CONTRIBUTING.md) for local setup, verification commands, and PR guidelines.
- **Security:** See [SECURITY.md](SECURITY.md) for our privacy-first security architecture and responsible vulnerability disclosure.
