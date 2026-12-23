# Contributing to MyScrumMaster

Contributions are welcome. Keep changes focused, minimal, and consistent with the codebase rules in [AGENTS.md](AGENTS.md).

## Local Setup (Zero-Infra Mode)

No PostgreSQL or Redis instance is required to develop locally — `MSM.UI` automatically runs in-memory when connection strings are empty:

```bash
# 1. Start the .NET 10 API + SignalR hub (http://localhost:5126)
dotnet run --project MSM.UI

# 2. Start the React 19 dashboard (http://localhost:5173)
cd MSM.WEB && npm install && npm run dev
```

## Architecture & Conventions

See [AGENTS.md](AGENTS.md) for the full coding standard. Key rules:
- **English only** across code, API errors, UI copy, docs, and tests.
- **Strict `Abstract/` vs `Concrete/` separation** across all `MSM.*` projects (`Abstract/` contains interfaces only).
- **No exceptions for expected errors** — return `ServiceResult` from `MSM.BL` and map to `ProblemDetails` in controllers.
- **Never commit secrets** (use `.NET User Secrets` and `.env`).

## Verification Before Opening a PR

Run both checks and confirm **0 warnings, 0 errors**, and all tests passing:

```powershell
# Backend (Release avoids Debug file locks when IDE is running)
dotnet build MyScrumMasterApi.slnx -c Release --no-restore --disable-build-servers -m:1
dotnet test MSM.Tests/MSM.Tests.csproj -c Release --no-build --disable-build-servers

# Frontend (use npm.cmd on Windows PowerShell)
cd MSM.WEB && npm run build
```

## Pull Request Checklist

- [ ] Scoped to a single clear change with unit tests in `MSM.Tests` for new or modified logic.
- [ ] Backend Release build + tests pass with 0 warnings.
- [ ] Frontend TypeScript + Vite build passes with 0 errors.
- [ ] No secrets, local `.env`, or unrelated files included.
