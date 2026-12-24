<img src="MSM.WEB/public/favicon.svg" alt="MSM logo" width="72">

# MyScrumMaster (MSM)

[![CI](https://github.com/Abdulhadialayoub/myscrummaster/actions/workflows/ci.yml/badge.svg)](https://github.com/Abdulhadialayoub/myscrummaster/actions/workflows/ci.yml)
[![License: MIT](https://img.shields.io/badge/License-MIT-F4F4F5.svg)](LICENSE)

MyScrumMaster is a shared project plan and live activity view for teams that code with AI agents (Claude, Cursor, Codex, Antigravity, OpenCode).

Before anyone starts a task, MSM shows whether a teammate, or a teammate's agent, is already working on it. Only file paths, branch names, line counts, and symbol names reach the server. **Source code never does.**

**[Open the live site](https://myscrummaster.vercel.app)**

![MyScrumMaster home page](docs/images/home.png)

## What It Does

- **Live Team Radar:** who is working on which branch and files right now.
- **Real time:** when a teammate starts working, moves or finishes a task, or sends a message, every open dashboard updates at once and the tray app sends a Windows notification.
- **Conflict alerts:** a warning while the change is still local, not at merge time.
- **Project Plan and Project Map:** milestones, sections, and tasks, imported from `plan.md` or edited on the board. **Mind Map** opens the whole project on one large, live page.
- **Diagrams that follow the plan:** use case, sequence, flow, data, and state diagrams, drawn by you or your AI agent. Steps that are plan tasks take the color of their status.
- **AI agent tools (MCP):** agents check for conflicts, claim a task, and update the plan and its diagrams themselves.
- **Windows tray app:** conflict alerts, live team news, your open tasks, and a small team chat without opening the browser.

## Built With

- **Backend:** .NET 10, ASP.NET Core, EF Core, PostgreSQL with pgvector, SignalR
- **Frontend:** React 19, TypeScript, Vite, Tailwind CSS
- **Desktop and agents:** Windows tray app (WinForms), `msm` command, MCP server
- **Quality:** xUnit and Vitest tests, run by GitHub Actions on every push

## Quick Start

You need the .NET 10 SDK and Node.js 22. No database is required: without connection strings, data stays in memory until the server stops.

```bash
# Terminal 1: API on http://localhost:5126
dotnet run --project MSM.UI

# Terminal 2: dashboard on http://localhost:5173
cd MSM.WEB
npm install
npm run dev
```

Open `http://localhost:5173` and sign up. The first account becomes the Super Admin, which only manages the platform, so sign up again with a second email to use projects. Then [connect your repository and AI tool](docs/cli-and-mcp.md).

## Install the Tray App (Windows)

Run this in PowerShell, with the address of your MSM server. Your **CLI & Tray** page shows the exact command:

```powershell
irm https://your-server/install.ps1 | iex
```

Then open **MyScrumMaster Tray** from the Start menu.

## Documentation

**Use it**

- [CLI, tray app, and AI agents](docs/cli-and-mcp.md)
- [Run it on a server](docs/deployment.md)
- [Try it with a small team for a week](docs/trial.md)

**Build it**

- [Architecture](docs/architecture.md)
- [Backend guide](docs/backend.md) and [frontend guide](MSM.WEB/README.md)
- API reference: run the server and open `/swagger`
- [Design system](docs/design-system.md)
- [Contributing](.github/CONTRIBUTING.md), with or without AI
- [Roadmap](docs/roadmap.md)
- [Report a security problem](.github/SECURITY.md)

## License

[MIT](LICENSE)
