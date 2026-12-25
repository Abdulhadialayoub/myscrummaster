# Architecture

```mermaid
flowchart LR
  subgraph PC[Developer's computer]
    Agent[AI agent] -- MCP over stdio --> CLI[msm CLI]
    Tray[msm-tray]
    Git[(Local Git repository)]
    CLI -- reads --> Git
    Tray -- reads --> Git
  end
  subgraph Server
    API[MSM.UI: REST API + SignalR] --> BL[MSM.BL: business rules]
    BL --> DAL[MSM.DAL: data access]
    DAL --> PG[(PostgreSQL or memory)]
    BL --> Live[(Redis or memory: live activity)]
  end
  CLI -- HTTPS + token --> API
  Tray -- HTTPS + SignalR --> API
  Web[MSM.WEB dashboard] -- HTTPS + SignalR --> API
  DevOps[Azure DevOps] -- webhooks --> API
```

A full example, from starting a task to the conflict alert, is in the [sequence diagram](msm-sequence.md).

## Projects

| Project | Responsibility | May depend on |
| :--- | :--- | :--- |
| `MSM.COMMON` | DTOs, enums, error codes, `ServiceResult` | nothing |
| `MSM.DAL` | Entities, migrations, repositories (PostgreSQL and in-memory) | `COMMON` |
| `MSM.BL` | Business rules, validators, shared helpers | `COMMON`, `DAL` |
| `MSM.UI` | Controllers, SignalR hub, authentication, website hosting | `COMMON`, `DAL`, `BL` |
| `MSM.CLI` | `msm`: Git inspection, file watcher, MCP server | `COMMON` |
| `MSM.TRAY` | `msm-tray`: Windows tray app | `COMMON`, `CLI` |
| `MSM.WEB` | React dashboard and public pages ([guide](../MSM.WEB/README.md)) | the REST API |
| `MSM.Tests` | xUnit tests | all .NET projects except `MSM.TRAY` |

## What Is Stored

- **Sent by the CLI and tray:** file paths, branch, `+/-` line counts, names of touched methods and classes, and the task description.
- **Never sent:** file contents.
- **Live activity** is `Active` for 15 minutes after the last update, then `Idle`, then `Stale` after 4 hours. Stale work does not raise conflict alerts, and it disappears after 24 hours.
- **Plans, members, claims, and Azure DevOps events** are kept in PostgreSQL.

## How Overlaps Are Found

MSM compares file paths, folders, branch names, and words in the task description, including common synonyms such as `sign-in` and `auth`. Matching by meaning (embeddings) is not built yet; see the [roadmap](roadmap.md).

## Access Rules

- The dashboard signs in with a JWT. The CLI, tray app, and agents use a personal access token (`msm_pat_...`), stored only as a hash.
- The tray app can sign in through the website: after you approve, the browser hands a two-minute code to the app on the same computer, and only that app can exchange it for a token.
- The server takes the user's identity from the token, never from the request body.
- A project is visible only to its **active members** and to Admins. An invited person becomes active after entering the invite code.
- One repository name belongs to one project.
- Requests are limited per minute: 20 per IP address for sign-in, password and 2FA actions, and 120 per user (or IP address when signed out) for the rest. Health checks are not limited.
- A disabled account cannot sign in, and its sessions and access tokens stop working at once. The server then answers `401` with the code `AUTH_ACCOUNT_DISABLED`, so the website and the tray app tell the person to contact their administrator.

### Roles

| Role | Where | What it does |
|---|---|---|
| Super Admin (`Admin` in the API) | Whole platform | Adds, disables and deletes accounts, changes global roles, deletes projects. The dashboard shows it no project pages. |
| Developer | Whole platform | Creates and joins projects. |
| Owner, Maintainer | One project | Adds and removes members. Only the Owner deletes the project. |
| Member | One project | Works on the plan. |

Everyone can leave a project without approval, and the others are told. The only Owner first makes another active member an Owner. Access and live updates stop at once; the person's tasks stay in the plan.

More in [SECURITY.md](../.github/SECURITY.md).
