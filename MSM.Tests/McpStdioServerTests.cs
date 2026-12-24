using System.Text.Json;
using MSM.CLI.Config;
using MSM.CLI.Git;
using MSM.CLI.Mcp;
using MSM.COMMON.Dtos;
using MSM.COMMON.Enums;
using Xunit;

namespace MSM.Tests;

public class McpStdioServerTests
{
    [Fact]
    public async Task InitializeToolsListAndToolCall_ReturnsValidJsonRpcResponses()
    {
        var inputLines = string.Join('\n',
        [
            """{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":"2024-11-05"}}""",
            """{"jsonrpc":"2.0","method":"notifications/initialized"}""",
            """{"jsonrpc":"2.0","id":2,"method":"tools/list"}""",
            """{"jsonrpc":"2.0","id":3,"method":"tools/call","params":{"name":"msm_check_overlap","arguments":{"task_description":"Auth service","planned_files":["Services/AuthService.cs"]}}}"""
        ]) + "\n";

        var input = new StringReader(inputLines);
        var output = new StringWriter();
        var error = new StringWriter();

        var fakeClient = new FakeMsmApiClient
        {
            OverlapResponse = new OverlapCheckResponseDto(
                true,
                OverlapStatus.InProgress,
                [
                    new OverlapMatchDto(
                        "abdulhadi@company.com",
                        "Abdulhadi",
                        "feature/auth",
                        ActivityStatus.Active,
                        OverlapStatus.InProgress,
                        0.85,
                        ["Services/AuthService.cs"],
                        "JWT auth",
                        DateTime.UtcNow)
                ],
                "Coordinate with Abdulhadi.")
        };

        var server = new McpStdioServer(
            ".",
            new CliConfig { DeveloperEmail = "mehmet@company.com" },
            new FakeGitInspector(new RepoContext("C:/repo", "MyScrumMasterApi", "main", [])),
            fakeClient,
            input,
            output,
            error);

        await server.RunAsync();

        var lines = output.ToString()
            .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries);

        // notifications/initialized produces no response -> 3 responses expected
        Assert.Equal(3, lines.Length);

        using var initDoc = JsonDocument.Parse(lines[0]);
        Assert.Equal("msm", initDoc.RootElement.GetProperty("result").GetProperty("serverInfo").GetProperty("name").GetString());

        using var toolsDoc = JsonDocument.Parse(lines[1]);
        var toolNames = toolsDoc.RootElement
            .GetProperty("result")
            .GetProperty("tools")
            .EnumerateArray()
            .Select(t => t.GetProperty("name").GetString())
            .ToList();
        Assert.Equal(
            [
                "msm_get_plan",
                "msm_get_messages",
                "msm_get_diagrams",
                "msm_get_team_activity",
                "msm_get_context",
                "msm_start_task",
                "msm_check_overlap",
                "msm_claim_task",
                "msm_update_plan_item",
                "msm_add_plan_item",
                "msm_sync_plan",
                "msm_save_diagram",
                "msm_post_message",
                "msm_list_projects",
                "msm_create_project"
            ],
            toolNames);

        // The pages people read must name the same tools the AI gets.
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(root.FullName, "MyScrumMaster.slnx")))
            root = root.Parent!;
        foreach (var page in new[] { "docs/cli-and-mcp.md", "MSM.WEB/src/components/docs/mcpTools.ts" })
        {
            var text = File.ReadAllText(Path.Combine(root.FullName, page));
            Assert.All(toolNames, name => Assert.Contains(name!, text));
        }

        using var callDoc = JsonDocument.Parse(lines[2]);
        Assert.False(callDoc.RootElement.GetProperty("result").GetProperty("isError").GetBoolean());
        var textPayload = callDoc.RootElement.GetProperty("result").GetProperty("content")[0].GetProperty("text").GetString();
        Assert.Contains("\"developer\":\"Abdulhadi\"", textPayload);
        Assert.Contains("\"status\":\"InProgress\"", textPayload);
        Assert.Equal("mehmet@company.com", fakeClient.LastOverlapRequest?.RequesterEmail);
        Assert.Equal("MyScrumMasterApi", fakeClient.LastOverlapRequest?.RepositoryName);
    }

    [Fact]
    public async Task StartTask_StopsOnConflictUntilConfirmed_ThenAlertsOnLaterCalls()
    {
        var item = new PlanItemDto(
            Guid.NewGuid(), Guid.NewGuid(), "shop", "Login API", null, "Returns a JWT", PlanItemStatus.Todo, "High",
            null, null, null, null, ["Services/AuthService.cs"], DateTime.UtcNow, DateTime.UtcNow);
        var client = new FakeMsmApiClient { Plan = [item, item with { Id = Guid.NewGuid(), Title = "Old", Status = PlanItemStatus.Done }] };
        var git = new FakeGitInspector(new RepoContext("C:/repo", "shop", "feature/login", []));
        var server = new McpStdioServer(".", new CliConfig { DeveloperEmail = "me@company.com" }, git, client, error: new StringWriter());

        Task<string> CallAsync(string tool, string args) => CallToolAsync(server, tool, args);

        var plan = await CallAsync("msm_get_plan", "{}");
        Assert.Contains("Login API", plan);
        Assert.Contains("\"done\":1", plan);
        Assert.DoesNotContain("Old", plan);
        Assert.DoesNotContain("TEAM ALERT", plan);

        client.OverlapResponse = new OverlapCheckResponseDto(true, OverlapStatus.DirectConflict,
            [new OverlapMatchDto("ali@company.com", "Ali", "feature/x", ActivityStatus.Active, OverlapStatus.DirectConflict,
                0.95, ["Services/AuthService.cs"], null, DateTime.UtcNow)],
            "Ali is on the same file.");

        Assert.Contains("\"started\":false", await CallAsync("msm_start_task", $$"""{"item_id":"{{item.Id}}"}"""));
        Assert.Null(client.LastClaim);

        Assert.Contains("\"started\":true", await CallAsync("msm_start_task", $$"""{"item_id":"{{item.Id}}","confirm":true}"""));
        Assert.Equal(["Services/AuthService.cs"], client.LastClaim!.PlannedFiles);

        Assert.Contains("TEAM ALERT", await CallAsync("msm_get_plan", "{}"));
    }

    [Fact]
    public async Task Agent_IsNamedByItsTool_AndAnnouncesItsTaskUntilItIsFinished()
    {
        var item = new PlanItemDto(
            Guid.NewGuid(), Guid.NewGuid(), "shop", "Login API", null, null, PlanItemStatus.Todo, "High",
            null, null, null, null, ["src/login.cs"], DateTime.UtcNow, DateTime.UtcNow);
        var sameFile = item with { Id = Guid.NewGuid(), Title = "Login page" };
        var announced = new List<string>();
        McpStdioServer? server = null;
        server = new McpStdioServer(
            ".", new CliConfig { DeveloperEmail = "me@company.com" },
            new FakeGitInspector(new RepoContext("C:/repo", "shop", "main", [])),
            new FakeMsmApiClient { Plan = [item, sameFile] }, error: new StringWriter(),
            announceWork: _ => { announced.Add(string.Join(",", server!.Agent.Tasks)); return Task.CompletedTask; });

        using var initialize = JsonDocument.Parse("""{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"clientInfo":{"name":"Kiro"}}}""");
        await server.HandleMessageAsync(initialize.RootElement);
        Assert.Equal("Kiro", server.Agent.Name);

        await CallToolAsync(server, "msm_start_task", $$"""{"item_id":"{{item.Id}}"}""");
        Assert.Equal(["src/login.cs"], server.Agent.Files);
        await CallToolAsync(server, "msm_update_plan_item", $$"""{"item_id":"{{Guid.NewGuid()}}","status":"Done"}""");
        // A subagent of the same window must wait for the file.
        Assert.Contains("\"started\":false", await CallToolAsync(server, "msm_start_task", $$"""{"item_id":"{{sameFile.Id}}"}"""));
        await CallToolAsync(server, "msm_update_plan_item", $$"""{"item_id":"{{item.Id}}","status":"InReview"}""");

        Assert.Contains("\"started\":true", await CallToolAsync(server, "msm_start_task", $$"""{"item_id":"{{sameFile.Id}}"}"""));

        Assert.Equal(["Login API", "", "Login page"], announced);
    }

    private static async Task<string> CallToolAsync(McpStdioServer server, string tool, string args)
    {
        using var doc = JsonDocument.Parse($$$"""{"jsonrpc":"2.0","id":1,"method":"tools/call","params":{"name":"{{{tool}}}","arguments":{{{args}}}}}""");
        using var response = JsonDocument.Parse((await server.HandleMessageAsync(doc.RootElement))!);
        return string.Join("\n", response.RootElement.GetProperty("result").GetProperty("content")
            .EnumerateArray().Select(c => c.GetProperty("text").GetString()));
    }

    [Fact]
    public async Task ProjectTools_CreateAProject_ThenAddAndEditItsTasks()
    {
        var client = new FakeMsmApiClient();
        var git = new FakeGitInspector(new RepoContext("C:/repo", "shop", "main", []));
        var server = new McpStdioServer(".", new CliConfig { DeveloperEmail = "me@company.com" }, git, client, error: new StringWriter());

        Assert.Contains("msm_create_project", await CallToolAsync(server, "msm_add_plan_item", """{"title":"Login API"}"""));
        Assert.Null(client.LastCreatedItem);

        Assert.Contains("INVITE", await CallToolAsync(server, "msm_create_project", """{"name":"Online Shop"}"""));
        var project = Assert.Single(client.Projects);
        Assert.Equal("shop", project.RepositoryName);
        Assert.Contains("\"isCurrentRepository\":true", await CallToolAsync(server, "msm_list_projects", "{}"));

        await CallToolAsync(server, "msm_add_plan_item", """{"title":"Login API","section":"Backend"}""");
        Assert.Equal(project.Id, client.LastCreatedItem!.Value.ProjectId);
        Assert.Equal(("Login API", "Backend", "Medium"),
            (client.LastCreatedItem.Value.Request.Title, client.LastCreatedItem.Value.Request.Section, client.LastCreatedItem.Value.Request.Priority));

        var id = Guid.NewGuid();
        Assert.Contains("Nothing to change", await CallToolAsync(server, "msm_update_plan_item", $$"""{"item_id":"{{id}}"}"""));
        Assert.Null(client.LastUpdate);
        await CallToolAsync(server, "msm_update_plan_item", $$"""{"item_id":"{{id}}","title":"Sign-in API"}""");
        Assert.Equal(new UpdatePlanItemRequestDto(null, null, null, null, "Sign-in API"), client.LastUpdate);
        await CallToolAsync(server, "msm_update_plan_item", $$"""{"item_id":"{{id}}","status":"Done"}""");
        Assert.Equal("main", client.LastUpdate!.LinkedBranch);

        Assert.Contains("Unknown kind", await CallToolAsync(server, "msm_save_diagram", """{"title":"Checkout","kind":"7","source":"x"}"""));
        await CallToolAsync(server, "msm_save_diagram", """{"title":"Checkout","kind":"Sequence","source":"sequenceDiagram"}""");
        Assert.DoesNotContain("sequenceDiagram", await CallToolAsync(server, "msm_get_diagrams", "{}"));
        Assert.Contains("sequenceDiagram", await CallToolAsync(server, "msm_get_diagrams", """{"title":"checkout"}"""));

        await CallToolAsync(server, "msm_post_message", $$"""{"item_id":"{{id}}","text":"API is ready"}""");
        Assert.Contains("API is ready", await CallToolAsync(server, "msm_get_messages", $$"""{"item_id":"{{id}}"}"""));
        Assert.Equal("[]", await CallToolAsync(server, "msm_get_messages", "{}"));
    }

    [Fact]
    public async Task PlanFileReader_SendsOnlyHeadingsAndTasks_AndStaysInsideRepository()
    {
        var parent = Directory.CreateTempSubdirectory("msm-plan-");
        try
        {
            var repo = parent.CreateSubdirectory("repo").FullName;
            await File.WriteAllTextAsync(Path.Combine(repo, "plan.md"), """
                ## Milestone: Login
                Private notes about the customer.
                ```bash
                # secret comment
                - [ ] not a task
                ```
                ### Backend
                - [ ] Login API
                """);
            await File.WriteAllTextAsync(Path.Combine(parent.FullName, "outside.md"), "- [ ] Outside");
            await File.WriteAllTextAsync(Path.Combine(repo, "secrets.txt"), "- [ ] Secret");

            var sent = await PlanFileReader.ReadTaskLinesAsync(repo, "plan.md");

            Assert.Equal("## Milestone: Login\n### Backend\n- [ ] Login API", sent);
            await Assert.ThrowsAsync<ArgumentException>(() => PlanFileReader.ReadTaskLinesAsync(repo, "../outside.md"));
            await Assert.ThrowsAsync<ArgumentException>(() => PlanFileReader.ReadTaskLinesAsync(repo, "secrets.txt"));
        }
        finally
        {
            parent.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task MalformedJsonNonObjectAndInvalidEnum_FollowJsonRpc20Spec()
    {
        var inputLines = string.Join('\n',
        [
            "{invalid json",
            "[1, 2, 3]",
            """{"jsonrpc":"2.0","id":9,"method":"tools/call","params":{"name":"msm_update_plan_item","arguments":{"item_id":"11111111-1111-1111-1111-111111111111","status":"999"}}}"""
        ]) + "\n";

        var output = new StringWriter();
        var server = new McpStdioServer(
            ".",
            new CliConfig { DeveloperEmail = "dev@company.com" },
            new FakeGitInspector(new RepoContext("C:/repo", "MyScrumMasterApi", "main", [])),
            new FakeMsmApiClient(),
            new StringReader(inputLines),
            output,
            new StringWriter());

        await server.RunAsync();

        var lines = output.ToString().Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(3, lines.Length);

        using var parseErr = JsonDocument.Parse(lines[0]);
        Assert.True(parseErr.RootElement.TryGetProperty("id", out var parseId));
        Assert.Equal(JsonValueKind.Null, parseId.ValueKind);
        Assert.Equal(-32700, parseErr.RootElement.GetProperty("error").GetProperty("code").GetInt32());

        using var invalidReq = JsonDocument.Parse(lines[1]);
        Assert.True(invalidReq.RootElement.TryGetProperty("id", out var reqId));
        Assert.Equal(JsonValueKind.Null, reqId.ValueKind);
        Assert.Equal(-32600, invalidReq.RootElement.GetProperty("error").GetProperty("code").GetInt32());

        using var badStatus = JsonDocument.Parse(lines[2]);
        Assert.True(badStatus.RootElement.GetProperty("result").GetProperty("isError").GetBoolean());
    }

    [Fact]
    public async Task ImportPlanPrompt_IsListed_AndNamesTheChosenFile()
    {
        var server = new McpStdioServer(".", new CliConfig(), new FakeGitInspector(new RepoContext("C:/repo", "shop", "main", [])), new FakeMsmApiClient());

        async Task<string> SendAsync(string method, string parameters)
        {
            using var doc = JsonDocument.Parse($$"""{"jsonrpc":"2.0","id":1,"method":"{{method}}","params":{{parameters}}}""");
            return (await server.HandleMessageAsync(doc.RootElement))!;
        }

        Assert.Contains("import_plan", await SendAsync("prompts/list", "{}"));
        Assert.Contains("docs/notes.md", await SendAsync("prompts/get", """{"name":"import_plan","arguments":{"file":"docs/notes.md"}}"""));
        Assert.Contains("plan.md", await SendAsync("prompts/get", """{"name":"import_plan"}"""));
        Assert.Contains("-32602", await SendAsync("prompts/get", """{"name":"other"}"""));
    }
}
