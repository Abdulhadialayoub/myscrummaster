# Backend Guide

.NET 10, ASP.NET Core, EF Core, PostgreSQL. Read the [architecture](architecture.md) first. The full coding rules are in [AGENTS.md](../AGENTS.md), section 2.

## Run It

```bash
dotnet run --project MSM.UI
```

| Address | Purpose |
| :--- | :--- |
| `http://localhost:5126/health` | Health check |
| `http://localhost:5126/swagger` | Try the API in the browser |
| `http://localhost:5126/openapi/v1.json` | The API description, for client generators and Postman |
| `/hubs/team` | SignalR live updates |

### With PostgreSQL and Redis

Set `POSTGRES_PASSWORD` in `.env` (see `.env.example`), then start both:

```bash
docker compose up -d
```

Keep connection strings in .NET User Secrets, never in a tracked file:

```bash
dotnet user-secrets set "ConnectionStrings:Postgres" "Host=localhost;Port=5432;Database=msm;Username=msm;Password=<your-password>" --project MSM.UI
dotnet user-secrets set "ConnectionStrings:Redis" "localhost:6379" --project MSM.UI
```

In Development, the server applies database migrations when it starts. Do not point it at a database you cannot afford to change.

## Where Code Goes

| You are adding | Put it in |
| :--- | :--- |
| A request or response shape | `MSM.COMMON/Dtos/` (`record`) |
| An input check | `MSM.BL/Validators/` |
| A business rule | A service: interface in `MSM.BL/Abstract/`, class in `MSM.BL/Concrete/` |
| A database query | A repository in `MSM.DAL/Concrete/` **and** its copy in `Concrete/InMemory/` |
| An endpoint | `MSM.UI/Controllers/`: validate, call one service, return `ToActionResult` |
| A table or column | `MSM.DAL/Entities/`, then an EF Core migration |

Register new services in `MSM.UI/Program.cs`. Validators are registered automatically.

## Reuse Before You Write

| Need | Use |
| :--- | :--- |
| Is this user in the project? | `ProjectMembershipHelper.FindActiveMember` |
| Send a live event to everyone in a project | `ProjectMembershipHelper.GetActiveDeveloperIds` |
| Load a project only if this user may use it | `IProjectRepository.EnsureAccessAsync` (in `ProjectMembershipHelper`) |
| Encrypt or read a stored secret or message | `TotpHelper.ProtectSecret` / `TryUnprotectSecret` |
| Find who a message mentions | `MentionHelper.FindMentions` |
| Normalize a path, shorten text, compare words | `PathAndTextHelper` |
| Read Azure DevOps JSON | `AzureDevOpsJsonHelper` |
| Turn a stored event into a DTO | `RepositoryEventMapper.ToContextItem` |
| Find the Git repositories on this computer | `RepositoryFinder.Find` (`MSM.CLI`) |
| Know which AI tools are supported and installed | `AiTool.All` and `IsInstalled` (`MSM.CLI`) |
| Build a window, button, list, or message of the tray app | `ThemedForm`, `ThemedButton`, `IconButton`, `CardList`, `MessageDialog`, `Theme.RoundedRectangle` (`MSM.TRAY`) |
| Show a small window above the clock in the tray app | `CornerForm`, or `CornerMessageForm` with the logo, a title, and a text (`MSM.TRAY`) |
| Notify the user of the tray app | `Notify` in `TrayApplicationContext` |
| Say what a teammate works on now | `TeamDigest.WorkOf` (`MSM.CLI`) |
| Announce a task | `ITaskClaimService.ClaimAsync` |
| Return an expected error | `ServiceResult` with a code from `ApiErrorCodes` |
| Validate a request in a controller | `MsmControllerBase.ValidateRequestAsync` |

## Azure DevOps

**Webhooks:** in **Project Settings > Service hooks**, create a Web Hooks subscription for *Code pushed*, *Pull request created*, and *Pull request updated*, with the URL `https://<your-server>/api/webhooks/azure-devops`. Send the value of `Msm:WebhookSecret` in the `X-MSM-Webhook-Secret` header or as the Basic Auth password.

**Manual sync:** open **Azure DevOps Stream** in the dashboard, choose **Connect Azure DevOps**, then **Sync Now**.

## Test

```powershell
dotnet build MyScrumMaster.slnx -c Release --no-restore --disable-build-servers -m:1
dotnet test MSM.Tests/MSM.Tests.csproj -c Release --no-build --disable-build-servers
```

`Release` avoids file locks when Visual Studio is running the API. On a fresh clone, run `dotnet restore MyScrumMaster.slnx` first.
