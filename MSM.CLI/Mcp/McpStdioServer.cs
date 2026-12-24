using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using MSM.CLI.Abstract;
using MSM.CLI.Config;
using MSM.CLI.Git;
using MSM.CLI.Init;
using MSM.COMMON.Dtos;
using MSM.COMMON.Enums;

namespace MSM.CLI.Mcp;

public class McpStdioServer(
    string repoPath,
    CliConfig config,
    IGitInspector gitInspector,
    IMsmApiClient apiClient,
    TextReader? input = null,
    TextWriter? output = null,
    TextWriter? error = null)
{
    private static readonly JsonSerializerOptions WireJsonOptions = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private static readonly JsonSerializerOptions ErrorWireJsonOptions = new(JsonSerializerDefaults.Web);

    // Tool results are read by a model, so keep them short: no indentation, nulls or escapes, and enum names instead of numbers.
    private static readonly JsonSerializerOptions ToolJsonOptions = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter() }
    };

    private const string Instructions =
        "MSM shares one plan and live work status across this team's developers and AI agents. "
        + "Before editing code, call msm_start_task with a plan item id (from msm_get_plan) or a short task description plus the files you expect to change. "
        + "If it returns started=false, or any result carries a TEAM ALERT, tell the developer before editing those files. "
        + "When finished, call msm_update_plan_item with InReview or Done. "
        + "If MSM has no project for this repository, offer to create one with msm_create_project.";

    private List<string> _startedFiles = [];

    private readonly TextReader _input = input ?? Console.In;
    private readonly TextWriter _output = output ?? Console.Out;
    private readonly TextWriter _error = error ?? Console.Error;

    public async Task RunAsync(CancellationToken cancellationToken = default)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            var line = await _input.ReadLineAsync(cancellationToken);
            if (line is null)
                break;

            if (string.IsNullOrWhiteSpace(line))
                continue;

            line = line.TrimStart('\uFEFF');
            if (string.IsNullOrWhiteSpace(line))
                continue;

            string? responseLine = null;
            try
            {
                using var doc = JsonDocument.Parse(line);
                responseLine = await HandleMessageAsync(doc.RootElement, cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (JsonException ex)
            {
                responseLine = SerializeError(null, -32700, $"Parse error: {ex.Message}");
            }
            catch (Exception ex)
            {
                await _error.WriteLineAsync($"[msm-mcp] Unexpected error: {ex}");
                responseLine = SerializeError(null, -32603, ex.Message);
            }

            if (responseLine is not null)
            {
                await _output.WriteLineAsync(responseLine);
                await _output.FlushAsync(cancellationToken);
            }
        }
    }

    public async Task<string?> HandleMessageAsync(JsonElement message, CancellationToken cancellationToken = default)
    {
        if (message.ValueKind != JsonValueKind.Object)
            return SerializeError(null, -32600, "Invalid Request: JSON-RPC message must be an object.");

        var hasId = message.TryGetProperty("id", out var idElement) && idElement.ValueKind != JsonValueKind.Null;
        JsonElement? idCopy = hasId ? idElement.Clone() : null;

        if (!message.TryGetProperty("method", out var methodElement) || methodElement.ValueKind != JsonValueKind.String)
        {
            return hasId ? SerializeError(idCopy, -32600, "Invalid Request: missing method.") : null;
        }

        var method = methodElement.GetString()!;
        message.TryGetProperty("params", out var parameters);

        if (!hasId)
        {
            // Notifications (e.g. notifications/initialized) do not receive a JSON-RPC response.
            return null;
        }

        try
        {
            return method switch
            {
                "initialize" => SerializeResult(idCopy, BuildInitializeResult()),
                "ping" => SerializeResult(idCopy, new { }),
                "tools/list" => SerializeResult(idCopy, BuildToolsListResult()),
                "tools/call" => SerializeResult(idCopy, await ExecuteToolCallAsync(parameters, cancellationToken)),
                "prompts/list" => SerializeResult(idCopy, PlanPrompt.List()),
                "prompts/get" => PlanPrompt.Get(parameters) is { } prompt
                    ? SerializeResult(idCopy, prompt)
                    : SerializeError(idCopy, -32602, "Unknown prompt."),
                _ => SerializeError(idCopy, -32601, $"Method not found: {method}")
            };
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            await _error.WriteLineAsync($"[msm-mcp] Request '{method}' failed: {ex}");
            return SerializeError(idCopy, -32603, ex.Message);
        }
    }

    private static object BuildInitializeResult() => new
    {
        protocolVersion = "2024-11-05",
        capabilities = new
        {
            tools = new { listChanged = false },
            prompts = new { listChanged = false }
        },
        serverInfo = new
        {
            name = "msm",
            version = "0.1.0"
        },
        instructions = Instructions
    };

    private static object BuildToolsListResult() => new
    {
        tools = new object[]
        {
            new
            {
                name = "msm_start_task",
                description = "Call this first, before editing code. In one step it checks for conflicts, announces your work to the team, and moves the plan item to InProgress. Returns started=false without changing anything when a teammate is on the same files or already owns the item.",
                inputSchema = new
                {
                    type = "object",
                    properties = new
                    {
                        item_id = new { type = "string", description = "Plan item id from msm_get_plan. Omit for work that is not in the plan." },
                        task_description = new { type = "string", description = "Short description of the work. Required when item_id is omitted." },
                        planned_files = new { type = "array", items = new { type = "string" }, description = "File paths you expect to change, relative to the repository root." },
                        confirm = new { type = "boolean", description = "Set true only after the developer agreed to continue despite a started=false result." }
                    }
                }
            },
            new
            {
                name = "msm_check_overlap",
                description = "Checks whether another team member or AI agent is already working on a similar task, branch, or files in the repository before you write code.",
                inputSchema = new
                {
                    type = "object",
                    properties = new
                    {
                        task_description = new { type = "string", description = "Short description of the feature or task you plan to implement." },
                        planned_files = new { type = "array", items = new { type = "string" }, description = "Optional list of file paths you plan to create or modify." },
                        repository = new { type = "string", description = "Optional repository name override (defaults to current git repository)." }
                    },
                    required = new[] { "task_description" }
                }
            },
            new
            {
                name = "msm_claim_task",
                description = "Announces a task without checking conflicts or updating the plan. Prefer msm_start_task.",
                inputSchema = new
                {
                    type = "object",
                    properties = new
                    {
                        summary = new { type = "string", description = "Concise summary of the task you are starting." },
                        planned_files = new { type = "array", items = new { type = "string" }, description = "Optional list of file paths you expect to modify or create." },
                        repository = new { type = "string", description = "Optional repository name override." }
                    },
                    required = new[] { "summary" }
                }
            },
            new
            {
                name = "msm_get_team_activity",
                description = "Lists currently active and idle developers, their branches, modified files, and claimed tasks.",
                inputSchema = new
                {
                    type = "object",
                    properties = new
                    {
                        repository = new { type = "string", description = "Optional repository filter (defaults to current repository)." },
                        branch = new { type = "string", description = "Optional branch filter." }
                    }
                }
            },
            new
            {
                name = "msm_get_context",
                description = "Retrieves filtered active team work, recent Azure DevOps pushes, and pull request summaries relevant to your query or files.",
                inputSchema = new
                {
                    type = "object",
                    properties = new
                    {
                        query = new { type = "string", description = "Topic, feature, or question to retrieve relevant context for." },
                        files = new { type = "array", items = new { type = "string" }, description = "Optional file paths related to the task." },
                        repository = new { type = "string", description = "Optional repository name override." }
                    },
                    required = new[] { "query" }
                }
            },
            new
            {
                name = "msm_get_plan",
                description = "Lists open tasks in the shared project plan. Done tasks are counted but listed only with status=Done. Pass item_id for one task's description and acceptance criteria.",
                inputSchema = new
                {
                    type = "object",
                    properties = new
                    {
                        item_id = new { type = "string", description = "Return only this item, with full details." },
                        status = new { type = "string", description = "Optional filter: Todo, InProgress, InReview, or Done." },
                        milestone = new { type = "string", description = "Optional exact milestone name." },
                        section = new { type = "string", description = "Optional exact section name, e.g. Backend." },
                        repository = new { type = "string", description = "Optional repository name override." }
                    }
                }
            },
            new
            {
                name = "msm_sync_plan",
                description = "Sends the tasks in the repository's plan file to the shared project plan. Safe to repeat: existing tasks are updated, never duplicated or deleted. Format: '## Milestone: Name', then '### Section' (e.g. Backend), then '- [ ] [High] Task `path/File.cs`' ([/] in progress, [x] done). Ask the developer to approve the plan before syncing.",
                inputSchema = new
                {
                    type = "object",
                    properties = new
                    {
                        path = new { type = "string", description = "Markdown plan path relative to the repository root. Defaults to plan.md." }
                    }
                }
            },
            new
            {
                name = "msm_add_plan_item",
                description = "Adds one task to the shared project plan. For a whole plan, use msm_sync_plan instead.",
                inputSchema = new
                {
                    type = "object",
                    properties = new
                    {
                        title = new { type = "string", description = "Short task title." },
                        description = new { type = "string", description = "Optional details." },
                        acceptance_criteria = new { type = "string", description = "Optional conditions for the task to count as done." },
                        priority = new { type = "string", description = "Low, Medium (default), High, or Critical." },
                        milestone = new { type = "string", description = "Optional milestone name." },
                        section = new { type = "string", description = "Optional section name, e.g. Backend." },
                        assignee_email = new { type = "string", description = "Optional email of a project member." },
                        target_files = new { type = "array", items = new { type = "string" }, description = "Optional file paths the task will change." },
                        repository = new { type = "string", description = "Optional repository name override." }
                    },
                    required = new[] { "title" }
                }
            },
            new
            {
                name = "msm_list_projects",
                description = "Lists the MSM projects the developer belongs to, and marks the one linked to this repository.",
                inputSchema = new { type = "object", properties = new { } }
            },
            new
            {
                name = "msm_create_project",
                description = "Creates an MSM project for this repository, owned by the developer, and returns the invite code for teammates. Call it only after the developer agreed.",
                inputSchema = new
                {
                    type = "object",
                    properties = new
                    {
                        name = new { type = "string", description = "Project name shown to the team." },
                        description = new { type = "string", description = "Optional short description." },
                        repository = new { type = "string", description = "Optional repository name override (defaults to current git repository)." }
                    },
                    required = new[] { "name" }
                }
            },
            new
            {
                name = "msm_update_plan_item",
                description = "Changes a task in the shared project plan. Only the fields you pass are changed.",
                inputSchema = new
                {
                    type = "object",
                    properties = new
                    {
                        item_id = new { type = "string", description = "GUID of the plan item from msm_get_plan." },
                        status = new { type = "string", description = "Target status: Todo, InProgress, InReview, or Done." },
                        linked_branch = new { type = "string", description = "Optional branch name implementing this task." },
                        linked_pr_url = new { type = "string", description = "Optional pull request URL." },
                        title = new { type = "string", description = "New title." },
                        description = new { type = "string", description = "New description." },
                        assignee_email = new { type = "string", description = "Email of the project member who takes the task." }
                    },
                    required = new[] { "item_id" }
                }
            }
        }
    };

    private async Task<object> ExecuteToolCallAsync(JsonElement parameters, CancellationToken cancellationToken)
    {
        if (parameters.ValueKind != JsonValueKind.Object
            || !parameters.TryGetProperty("name", out var nameEl)
            || nameEl.ValueKind != JsonValueKind.String)
        {
            return ToolError("Missing tool name in tools/call params.");
        }

        var toolName = nameEl.GetString()!;
        parameters.TryGetProperty("arguments", out var args);

        try
        {
            var repoContext = await gitInspector.InspectIdentityAsync(repoPath, cancellationToken);
            var repoName = GetOptionalString(args, "repository") ?? repoContext.RepositoryName;
            var developerEmail = string.IsNullOrWhiteSpace(config.DeveloperEmail)
                ? "anonymous@local"
                : config.DeveloperEmail;

            object result = toolName switch
            {
                "msm_start_task" => await StartTaskAsync(args, repoContext, developerEmail, cancellationToken),

                "msm_check_overlap" => ToSummary(await apiClient.CheckOverlapAsync(
                    new OverlapCheckRequestDto(
                        developerEmail,
                        repoName,
                        repoContext.Branch,
                        GetRequiredString(args, "task_description"),
                        GetOptionalStringList(args, "planned_files")),
                    cancellationToken)),

                "msm_claim_task" => await ClaimTaskAsync(
                    developerEmail,
                    repoName,
                    repoContext.Branch,
                    GetRequiredString(args, "summary"),
                    GetOptionalStringList(args, "planned_files"),
                    cancellationToken),

                "msm_get_team_activity" => await apiClient.GetTeamActivityAsync(
                    repoName,
                    GetOptionalString(args, "branch"),
                    cancellationToken),

                "msm_get_context" => await apiClient.GetContextAsync(
                    new ContextRequestDto(
                        repoName,
                        GetRequiredString(args, "query"),
                        GetOptionalStringList(args, "files")),
                    cancellationToken),

                "msm_get_plan" => FilterPlan(
                    await apiClient.GetProjectPlanAsync(repoName, cancellationToken),
                    args),

                "msm_sync_plan" => await SyncPlanAsync(
                    repoContext.RepoRoot,
                    repoContext.RepositoryName,
                    GetOptionalString(args, "path") ?? "plan.md",
                    cancellationToken),

                "msm_add_plan_item" => ToSummary(await AddPlanItemAsync(args, repoName, cancellationToken)),

                "msm_list_projects" => (await apiClient.GetProjectsAsync(cancellationToken))
                    .Select(p => new
                    {
                        p.Name,
                        repository = p.RepositoryName,
                        p.Description,
                        role = p.CurrentUserRole,
                        members = p.MemberCount,
                        isCurrentRepository = RepositorySetup.IsRepository(p, repoContext.RepositoryName)
                    })
                    .ToList(),

                "msm_create_project" => await CreateProjectAsync(args, repoName, cancellationToken),

                "msm_update_plan_item" => ToSummary(await UpdatePlanItemAsync(args, repoContext.Branch, cancellationToken)),

                _ => throw new InvalidOperationException($"Unknown tool '{toolName}'.")
            };

            var content = new List<object> { new { type = "text", text = JsonSerializer.Serialize(result, ToolJsonOptions) } };

            // These two already report conflicts themselves.
            if (toolName is not ("msm_start_task" or "msm_check_overlap")
                && await BuildTeamAlertAsync(repoContext, developerEmail, cancellationToken) is { } alert)
            {
                content.Add(new { type = "text", text = alert });
            }

            return new { content, isError = false };
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            await _error.WriteLineAsync($"[msm-mcp] Tool '{toolName}' failed: {ex.Message}");
            return ToolError(ex.Message);
        }
    }

    private async Task<object> StartTaskAsync(
        JsonElement args,
        RepoContext repo,
        string developerEmail,
        CancellationToken cancellationToken)
    {
        PlanItemDto? item = null;
        if (GetOptionalString(args, "item_id") is { } rawItemId)
        {
            var itemId = ParseItemId(rawItemId);
            var plan = await apiClient.GetProjectPlanAsync(repo.RepositoryName, cancellationToken);
            item = plan.Find(i => i.Id == itemId)
                ?? throw new ArgumentException($"Plan item '{itemId}' is not in this repository's plan. Call msm_get_plan for current ids.");
        }

        var summary = GetOptionalString(args, "task_description")
            ?? item?.Title
            ?? throw new ArgumentException("Provide item_id or task_description.");
        var files = GetOptionalStringList(args, "planned_files")
            .Concat(item?.TargetFiles ?? [])
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var overlap = await apiClient.CheckOverlapAsync(
            new OverlapCheckRequestDto(developerEmail, repo.RepositoryName, repo.Branch, summary, files),
            cancellationToken);

        var reasons = new List<string>();
        if (overlap.Status == OverlapStatus.DirectConflict)
            reasons.Add(overlap.Recommendation);
        if (item?.Status == PlanItemStatus.Done)
            reasons.Add("This plan item is already Done.");
        if (!string.IsNullOrWhiteSpace(item?.AssigneeEmail)
            && !string.Equals(item.AssigneeEmail, developerEmail, StringComparison.OrdinalIgnoreCase))
        {
            reasons.Add($"This plan item is assigned to {item.AssigneeName ?? item.AssigneeEmail}.");
        }

        if (reasons.Count > 0 && !GetOptionalBool(args, "confirm"))
        {
            return new
            {
                started = false,
                reasons,
                conflicts = ToConflicts(overlap),
                next = "Tell the developer. Call again with confirm=true only if they agree to continue."
            };
        }

        await ClaimTaskAsync(developerEmail, repo.RepositoryName, repo.Branch, summary, files, cancellationToken);
        if (item is not null)
        {
            item = await apiClient.UpdatePlanItemAsync(
                item.Id,
                new UpdatePlanItemRequestDto(PlanItemStatus.InProgress, AssigneeEmail: null, LinkedBranch: repo.Branch, LinkedPrUrl: null),
                cancellationToken);
        }

        return new
        {
            started = true,
            branch = repo.Branch,
            item = item is null ? null : ToDetails(item),
            advice = overlap.HasOverlap ? overlap.Recommendation : null,
            conflicts = ToConflicts(overlap)
        };
    }

    private async Task<object> ClaimTaskAsync(
        string developerEmail,
        string repositoryName,
        string branch,
        string summary,
        List<string> files,
        CancellationToken cancellationToken)
    {
        var claim = await apiClient.ClaimTaskAsync(
            new TaskClaimRequestDto(developerEmail, config.DeveloperName, repositoryName, branch, summary, files),
            cancellationToken);
        _startedFiles = files;
        return new { claimed = claim.Summary, claim.PlannedFiles, claim.ExpiresAtUtc };
    }

    private async Task<string?> BuildTeamAlertAsync(
        RepoContext repo,
        string developerEmail,
        CancellationToken cancellationToken)
    {
        try
        {
            var local = await gitInspector.InspectAsync(repoPath, cancellationToken);
            var files = local.ModifiedFiles.Select(f => f.RelativePath)
                .Concat(_startedFiles)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Take(100)
                .ToList();
            if (files.Count == 0)
                return null;

            var overlap = await apiClient.CheckOverlapAsync(
                new OverlapCheckRequestDto(developerEmail, repo.RepositoryName, repo.Branch, "Files being edited", files),
                cancellationToken);

            // Same-file conflicts only: similar-topic matches on every call would train agents to ignore the alert.
            var conflicts = overlap.Matches
                .Where(m => m.Severity == OverlapStatus.DirectConflict)
                .Select(m => $"{m.DeveloperName ?? m.DeveloperEmail} on '{m.Branch}': {string.Join(", ", m.MatchedFiles)}")
                .ToList();
            return conflicts.Count == 0
                ? null
                : $"TEAM ALERT: teammates are changing files you are also working on. Tell the developer before editing them. {string.Join("; ", conflicts)}";
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            // The requested tool already succeeded, so a failed extra check must not turn it into an error.
            await _error.WriteLineAsync($"[msm-mcp] Conflict alert check failed: {ex.Message}");
            return null;
        }
    }

    private static object FilterPlan(List<PlanItemDto> plan, JsonElement args)
    {
        if (GetOptionalString(args, "item_id") is { } rawItemId)
        {
            var itemId = ParseItemId(rawItemId);
            return ToDetails(plan.Find(i => i.Id == itemId)
                ?? throw new ArgumentException($"Plan item '{itemId}' is not in this repository's plan."));
        }

        var status = GetOptionalString(args, "status") is { } rawStatus ? ParsePlanItemStatus(rawStatus) : (PlanItemStatus?)null;
        var milestone = GetOptionalString(args, "milestone");
        var section = GetOptionalString(args, "section");
        return new
        {
            total = plan.Count,
            done = plan.Count(i => i.Status == PlanItemStatus.Done),
            items = plan
                .Where(i => status is null ? i.Status != PlanItemStatus.Done : i.Status == status)
                .Where(i => milestone is null || string.Equals(i.Milestone, milestone, StringComparison.OrdinalIgnoreCase))
                .Where(i => section is null || string.Equals(i.Section, section, StringComparison.OrdinalIgnoreCase))
                .Select(ToSummary)
                .ToList()
        };
    }

    private static object ToSummary(PlanItemDto item) => new
    {
        item.Id,
        item.Title,
        item.Status,
        item.Priority,
        item.Milestone,
        item.Section,
        assignee = item.AssigneeName ?? item.AssigneeEmail,
        branch = item.LinkedBranch,
        files = item.TargetFiles.Count == 0 ? null : item.TargetFiles
    };

    private static object ToDetails(PlanItemDto item) => new
    {
        item.Id,
        item.Title,
        item.Status,
        item.Priority,
        item.Milestone,
        item.Section,
        item.Description,
        item.AcceptanceCriteria,
        assignee = item.AssigneeName ?? item.AssigneeEmail,
        branch = item.LinkedBranch,
        pullRequest = item.LinkedPrUrl,
        files = item.TargetFiles.Count == 0 ? null : item.TargetFiles
    };

    private static object ToSummary(OverlapCheckResponseDto overlap) => new
    {
        overlap.Status,
        overlap.Recommendation,
        conflicts = ToConflicts(overlap)
    };

    private static List<object>? ToConflicts(OverlapCheckResponseDto overlap)
        => overlap.Matches.Count == 0
            ? null
            : overlap.Matches.Select(m => (object)new
            {
                m.Severity,
                developer = m.DeveloperName ?? m.DeveloperEmail,
                m.Branch,
                activity = m.ActivityStatus,
                task = m.ActiveTaskSummary,
                files = m.MatchedFiles
            }).ToList();

    private async Task<object> SyncPlanAsync(
        string repoRoot,
        string repositoryName,
        string relativePath,
        CancellationToken cancellationToken)
    {
        var markdown = await PlanFileReader.ReadTaskLinesAsync(repoRoot, relativePath, cancellationToken);
        var items = await apiClient.SyncProjectPlanAsync(repositoryName, markdown, cancellationToken);
        return new
        {
            syncedTasks = items.Count,
            milestones = items.Select(i => i.Milestone).Where(m => m is not null).Distinct().ToList(),
            next = "Call msm_get_plan for task ids."
        };
    }

    private async Task<object> CreateProjectAsync(JsonElement args, string repositoryName, CancellationToken cancellationToken)
    {
        var project = await apiClient.CreateProjectAsync(
            new CreateProjectRequestDto(GetRequiredString(args, "name"), repositoryName, GetOptionalString(args, "description")),
            cancellationToken);
        return new
        {
            project.Name,
            repository = project.RepositoryName,
            project.InviteCode,
            next = "Teammates join on the website with the invite code. Add tasks with msm_sync_plan or msm_add_plan_item."
        };
    }

    private async Task<PlanItemDto> AddPlanItemAsync(JsonElement args, string repositoryName, CancellationToken cancellationToken)
    {
        var projects = await apiClient.GetProjectsAsync(cancellationToken);
        var project = projects.Find(p => RepositorySetup.IsRepository(p, repositoryName))
            ?? throw new ArgumentException($"The developer has no MSM project for '{repositoryName}'. Create it with msm_create_project, or ask its owner for an invite code.");
        return await apiClient.CreatePlanItemAsync(
            project.Id,
            new CreatePlanItemRequestDto(
                GetRequiredString(args, "title"),
                GetOptionalString(args, "description"),
                GetOptionalString(args, "acceptance_criteria"),
                GetOptionalString(args, "priority") ?? "Medium",
                GetOptionalString(args, "assignee_email"),
                TargetFiles: GetOptionalStringList(args, "target_files"),
                Milestone: GetOptionalString(args, "milestone"),
                Section: GetOptionalString(args, "section")),
            cancellationToken);
    }

    private async Task<PlanItemDto> UpdatePlanItemAsync(JsonElement args, string branch, CancellationToken cancellationToken)
    {
        var itemId = ParseItemId(GetRequiredString(args, "item_id"));
        var status = GetOptionalString(args, "status") is { } rawStatus ? ParsePlanItemStatus(rawStatus) : (PlanItemStatus?)null;
        var request = new UpdatePlanItemRequestDto(
            status,
            GetOptionalString(args, "assignee_email"),
            // Editing only the text of a task must not link it to the branch that happens to be open.
            GetOptionalString(args, "linked_branch") ?? (status is null ? null : branch),
            GetOptionalString(args, "linked_pr_url"),
            GetOptionalString(args, "title"),
            GetOptionalString(args, "description"));
        if (request == new UpdatePlanItemRequestDto(null, null, null, null))
            throw new ArgumentException("Nothing to change. Pass status, title, description, assignee_email, linked_branch, or linked_pr_url.");
        return await apiClient.UpdatePlanItemAsync(itemId, request, cancellationToken);
    }

    private static object ToolError(string message) => new
    {
        content = new[]
        {
            new { type = "text", text = $"Error: {message}" }
        },
        isError = true
    };

    private static string GetRequiredString(JsonElement args, string propertyName)
    {
        var value = GetOptionalString(args, propertyName);
        if (string.IsNullOrWhiteSpace(value))
            throw new ArgumentException($"Missing required argument '{propertyName}'.");
        return value;
    }

    private static string? GetOptionalString(JsonElement args, string propertyName)
    {
        if (args.ValueKind == JsonValueKind.Object
            && args.TryGetProperty(propertyName, out var prop)
            && prop.ValueKind == JsonValueKind.String)
        {
            var value = prop.GetString();
            return string.IsNullOrWhiteSpace(value) ? null : value;
        }
        return null;
    }

    private static bool GetOptionalBool(JsonElement args, string propertyName)
        => args.ValueKind == JsonValueKind.Object
            && args.TryGetProperty(propertyName, out var prop)
            && prop.ValueKind == JsonValueKind.True;

    private static Guid ParseItemId(string raw)
        => Guid.TryParse(raw, out var id)
            ? id
            : throw new ArgumentException($"Invalid item_id '{raw}'. Use an id from msm_get_plan.");

    private static List<string> GetOptionalStringList(JsonElement args, string propertyName)
    {
        if (args.ValueKind != JsonValueKind.Object
            || !args.TryGetProperty(propertyName, out var prop)
            || prop.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        var list = new List<string>();
        foreach (var item in prop.EnumerateArray())
        {
            if (item.ValueKind == JsonValueKind.String)
            {
                var value = item.GetString();
                if (!string.IsNullOrWhiteSpace(value))
                    list.Add(value);
            }
        }
        return list;
    }

    private static PlanItemStatus ParsePlanItemStatus(string raw)
    {
        if (Enum.TryParse<PlanItemStatus>(raw, ignoreCase: true, out var status)
            && Enum.IsDefined(status))
        {
            return status;
        }

        throw new ArgumentException($"Invalid status '{raw}'. Expected Todo, InProgress, InReview, or Done.");
    }

    private static string SerializeResult(JsonElement? id, object result)
        => JsonSerializer.Serialize(new { jsonrpc = "2.0", id, result }, WireJsonOptions);

    private static string SerializeError(JsonElement? id, int code, string message)
        => JsonSerializer.Serialize(new { jsonrpc = "2.0", id, error = new { code, message } }, ErrorWireJsonOptions);
}
