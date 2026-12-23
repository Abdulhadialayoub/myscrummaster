# MyScrumMaster — Purpose & Live Flow (Sequence)

## Purpose

MyScrumMaster gives **developers and AI coding agents** (Cursor, Claude Code, Antigravity, Codex) working in the same repository **pre-push visibility** into each other's active branches and edited files:

- Prevents duplicate work (two people writing the same service from scratch) and late merge conflicts.
- Local Git inspection is **100% read-only**: only file paths, branch names, `+/−` line counts, and touched symbol names are sent to the server—source code contents are never uploaded.
- The Web Dashboard and Windows System Tray display the live radar, conflict warnings, and optional sound alerts.
- Shared project planning (Kanban) and task claiming run in one place via MCP tools.

## Excalidraw Diagram

Editable scene: [`docs/msm-sequence.excalidraw`](./msm-sequence.excalidraw)

To open it:

1. Visit <https://excalidraw.com>.
2. Click **File → Open** (or drag the file onto the canvas) and select `msm-sequence.excalidraw`.
3. Every participant box, lifeline, and message arrow is independently editable.

## Mermaid Version (Automatically Rendered on GitHub)

```mermaid
sequenceDiagram
    autonumber
    actor Dev as Developer + AI Agent
    participant CLI as MSM.CLI (msm)
    participant API as MSM.UI API
    participant BL as MSM.BL Overlap Engine
    participant DB as PostgreSQL + pgvector
    participant Web as Web Dashboard / Tray

    Dev->>CLI: Creates branch & edits code locally
    Note over CLI: Git inspect (read-only): branch · file path · +/− lines · symbols<br/>Source code contents are never sent
    CLI->>API: POST /api/brain/heartbeat (PAT / JWT)
    API->>BL: Validate heartbeat & update active session
    BL->>DB: Persist active work & file metadata
    API->>Web: SignalR: ActivityUpdated
    Web-->>Dev: Live radar + sound alert on conflict
    Dev->>CLI: MCP: brain_check_overlap(task, files)
    CLI->>API: POST /api/brain/overlap/check
    API->>BL: OverlapEngine: files + plan + pgvector
    BL->>DB: Query active sessions + plan + embeddings
    DB-->>BL: Candidate overlaps + similarity score
    API-->>CLI: Result: who, which files, recommendation
    CLI-->>Dev: MCP response: reuse existing work / coordinate
    Dev->>CLI: brain_claim_task / brain_update_plan_item
    CLI->>API: POST /tasks/claim · update plan item
    API->>Web: SignalR: TaskClaimed / PlanItemUpdated
```

## Step-by-Step Breakdown

| # | Step | Component |
|---|------|-----------|
| 1 | Developer or AI agent switches branch and edits code locally | Developer / AI agent |
| 2 | Git changes are inspected read-only (files, branch, line diff, symbols) | `MSM.CLI` Git inspector |
| 3 | Active work is reported via `POST /api/brain/heartbeat` | `MSM.UI` `BrainController` |
| 4–5 | Heartbeat is validated and active session/file metadata is stored | `MSM.BL` + `MSM.DAL` |
| 6 | SignalR broadcasts `ActivityUpdated` | `/hubs/project-brain` |
| 7–9 | Before pushing, the agent calls `brain_check_overlap`; the overlap engine evaluates file, plan, and `pgvector` similarity | MCP → API → `MSM.BL` |
| 10–12 | Active sessions, plan items, and embeddings are queried; results identify who is working on which files | `MSM.DAL` + PostgreSQL |
| 13 | Agent acts on the response: builds on existing code or coordinates | MCP response |
| 14–16 | `brain_claim_task` / `brain_update_plan_item` claims work, updates the plan, and broadcasts live updates | MCP → API → SignalR |

## Layers

- `MSM.WEB` — React 19 + TypeScript + Vite (dashboard, plan, radar, sound preferences)
- `MSM.UI` — ASP.NET Core Web API, SignalR hub, PAT/JWT authentication
- `MSM.BL` — Business logic services, FluentValidation validators, overlap engine
- `MSM.DAL` — EF Core, PostgreSQL + `pgvector` entity/repository layer
- `MSM.CLI` (`msm`) — Local Git inspection and MCP stdio server
- `MSM.TRAY` (`msm-tray`) — Windows system tray notifications and sound alerts
