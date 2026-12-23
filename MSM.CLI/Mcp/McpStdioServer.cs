using System.Text.Json;
using System.Text.Json.Serialization;
using MSM.CLI.Abstract;
using MSM.CLI.Config;
using MSM.COMMON.Dtos;
using MSM.COMMON.Enums;

namespace MSM.CLI.Mcp;

public class McpStdioServer(
    string repoPath,
    CliConfig config,
    IGitInspector gitInspector,
    IBrainApiClient apiClient,
    TextReader? input = null,
    TextWriter? output = null,
    TextWriter? error = null)
{
    private static readonly JsonSerializerOptions WireJsonOptions = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private static readonly JsonSerializerOptions ErrorWireJsonOptions = new(JsonSerializerDefaults.Web);

    private static readonly JsonSerializerOptions PrettyJsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true
    };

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
            tools = new { listChanged = false }
        },
        serverInfo = new
        {
            name = "msm",
            version = "0.1.0"
        }
    };

    private static object BuildToolsListResult() => new
    {
        tools = new object[]
        {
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
                description = "Announces the task and planned files you are starting to work on so teammates and their AI agents avoid duplicating your work.",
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
                description = "Reads the shared project plan (Todo, InProgress, InReview, Done) including acceptance criteria, assignees, and target files.",
                inputSchema = new
                {
                    type = "object",
                    properties = new
                    {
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
                name = "msm_update_plan_item",
                description = "Updates a shared project plan item's status (Todo, InProgress, InReview, Done), linked branch, or linked PR URL.",
                inputSchema = new
                {
                    type = "object",
                    properties = new
                    {
                        item_id = new { type = "string", description = "GUID of the plan item from msm_get_plan." },
                        status = new { type = "string", description = "Target status: Todo, InProgress, InReview, or Done." },
                        linked_branch = new { type = "string", description = "Optional branch name implementing this task." },
                        linked_pr_url = new { type = "string", description = "Optional Azure DevOps pull request URL." }
                    },
                    required = new[] { "item_id", "status" }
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
                "msm_check_overlap" => await apiClient.CheckOverlapAsync(
                    new OverlapCheckRequestDto(
                        developerEmail,
                        repoName,
                        repoContext.Branch,
                        GetRequiredString(args, "task_description"),
                        GetOptionalStringList(args, "planned_files")),
                    cancellationToken),

                "msm_claim_task" => await apiClient.ClaimTaskAsync(
                    new TaskClaimRequestDto(
                        developerEmail,
                        config.DeveloperName,
                        repoName,
                        repoContext.Branch,
                        GetRequiredString(args, "summary"),
                        GetOptionalStringList(args, "planned_files")),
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

                "msm_get_plan" => await apiClient.GetProjectPlanAsync(
                    repoName,
                    cancellationToken),

                "msm_sync_plan" => await SyncPlanAsync(
                    repoContext.RepoRoot,
                    repoContext.RepositoryName,
                    GetOptionalString(args, "path") ?? "plan.md",
                    cancellationToken),

                "msm_update_plan_item" => await apiClient.UpdatePlanItemAsync(
                    Guid.Parse(GetRequiredString(args, "item_id")),
                    new UpdatePlanItemRequestDto(
                        ParsePlanItemStatus(GetRequiredString(args, "status")),
                        AssigneeEmail: null,
                        LinkedBranch: GetOptionalString(args, "linked_branch") ?? repoContext.Branch,
                        LinkedPrUrl: GetOptionalString(args, "linked_pr_url")),
                    cancellationToken),

                _ => throw new InvalidOperationException($"Unknown tool '{toolName}'.")
            };

            var text = JsonSerializer.Serialize(result, PrettyJsonOptions);
            return new
            {
                content = new[]
                {
                    new { type = "text", text }
                },
                isError = false
            };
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
