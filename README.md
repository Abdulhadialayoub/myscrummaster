# MyScrumMaster (MSM)

[![CI](https://github.com/Abdulhadialayoub/myscrummaster/actions/workflows/ci.yml/badge.svg)](https://github.com/Abdulhadialayoub/myscrummaster/actions/workflows/ci.yml)
[![License: MIT](https://img.shields.io/badge/License-MIT-F4F4F5.svg)](LICENSE)

MyScrumMaster is a shared project plan and live activity view for teams that code with AI agents (Claude, Cursor, Codex, Antigravity, OpenCode).

Before anyone starts a task, MSM shows whether a teammate, or a teammate's agent, is already working on it. Only file paths, branch names, line counts, and symbol names reach the server. **Source code never does.**

## What It Does

- **Live Team Radar:** who is working on which branch and files right now.
- **Conflict alerts:** a warning while the change is still local, not at merge time.
- **Project Plan and Project Map:** milestones, sections, and tasks, imported from `plan.md` or edited on the board.
- **AI agent tools (MCP):** agents check for conflicts, claim a task, and update the plan themselves.
- **Windows tray app:** live alerts and your open tasks without opening the browser.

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

Open `http://localhost:5173` and sign up. The first account becomes the Admin. Then [connect your repository and AI tool](docs/cli-and-mcp.md).

## Documentation

| I want to... | Read |
| :--- | :--- |
| Understand how the parts fit together | [Architecture](docs/architecture.md) |
| Work on the API or database | [Backend guide](docs/backend.md) |
| Work on the dashboard | [Frontend guide](MSM.WEB/README.md) |
| Follow the visual style | [Design system](DESIGN_SYSTEM.md) |
| Set up the CLI, tray app, or an AI agent | [CLI and MCP](docs/cli-and-mcp.md) |
| Run it on a server | [Deployment](DEPLOYMENT.md) |
| Try it with a small team for a week | [Team trial](docs/trial.md) |
| See what is planned | [Roadmap](docs/roadmap.md) |
| Contribute, with or without AI | [Contributing](CONTRIBUTING.md) |
| Report a security problem | [Security](SECURITY.md) |

## License

[MIT](LICENSE)
