using System.Text.Json;

namespace MSM.CLI.Init;

public static class AgentRulesGenerator
{
    private const string SharedWorkflowBody = """
        # MyScrumMaster Project Brain Coordination Rules

        This repository uses **MyScrumMaster (MSM) Project Brain** via MCP (`msm`) to prevent duplicate work across developers and AI agents.

        ## Required Workflow
        1. **Read Shared Plan**: Call `msm_get_plan` to check shared backlog tasks and acceptance criteria. When asked to plan, write `plan.md` (`## Milestone: Name`, `### Section`, `- [ ] Task`), get the developer's approval, then call `msm_sync_plan`.
        2. **Check Overlap First**: Call `msm_check_overlap` with your task description and planned files before creating or rewriting modules.
        3. **Pull Context**: Call `msm_get_context` to inspect related active branches, recent pushes, and pull requests.
        4. **Warn on Overlap**: If overlap is detected (`InProgress` or `DirectConflict`), inform the developer and build upon or coordinate with the existing branch instead of duplicating work.
        5. **Claim & Update Status**: Call `msm_claim_task` when starting a task and `msm_update_plan_item` to mark plan items `InProgress` / `InReview` / `Done`.
        """;

    private static readonly string CursorRuleContent = $"""
        ---
        description: Enforce MyScrumMaster Project Brain coordination before implementing features
        alwaysApply: true
        ---

        {SharedWorkflowBody.Trim()}
        """;

    private static readonly string AntigravityRuleContent = $"""
        ---
        trigger: always_on
        ---

        {SharedWorkflowBody.Trim()}
        """;

    public static List<string> InitializeRepository(string repoPath)
    {
        var fullRepoPath = Path.GetFullPath(string.IsNullOrWhiteSpace(repoPath) ? Directory.GetCurrentDirectory() : repoPath);
        var createdFiles = new List<string>();

        // 1. Cursor rule
        var cursorRulesDir = Path.Combine(fullRepoPath, ".cursor", "rules");
        Directory.CreateDirectory(cursorRulesDir);
        var cursorRulePath = Path.Combine(cursorRulesDir, "msm.mdc");
        if (!File.Exists(cursorRulePath))
        {
            File.WriteAllText(cursorRulePath, CursorRuleContent.TrimStart());
            createdFiles.Add(cursorRulePath);
        }

        // 2. Antigravity rule
        var agentRulesDir = Path.Combine(fullRepoPath, ".agent", "rules");
        Directory.CreateDirectory(agentRulesDir);
        var antigravityRulePath = Path.Combine(agentRulesDir, "msm.md");
        if (!File.Exists(antigravityRulePath))
        {
            File.WriteAllText(antigravityRulePath, AntigravityRuleContent.TrimStart());
            createdFiles.Add(antigravityRulePath);
        }

        // 3. Codex / cross-agent AGENTS.md
        var agentsMdPath = Path.Combine(fullRepoPath, "AGENTS.md");
        if (!File.Exists(agentsMdPath))
        {
            File.WriteAllText(agentsMdPath, SharedWorkflowBody.TrimStart());
            createdFiles.Add(agentsMdPath);
        }

        // 4. Claude Code CLAUDE.md
        var claudeMdPath = Path.Combine(fullRepoPath, "CLAUDE.md");
        if (!File.Exists(claudeMdPath))
        {
            File.WriteAllText(claudeMdPath, SharedWorkflowBody.TrimStart());
            createdFiles.Add(claudeMdPath);
        }

        return createdFiles;
    }

    public static string BuildMcpConfigSnippet(string ide, string executablePath, string repoPath)
    {
        var normalizedExe = (string.IsNullOrWhiteSpace(executablePath) ? "msm" : executablePath).Replace('\\', '/');
        var normalizedRepo = Path.GetFullPath(string.IsNullOrWhiteSpace(repoPath) ? "." : repoPath).Replace('\\', '/');

        var jsonBlock = JsonSerializer.Serialize(
            new
            {
                mcpServers = new Dictionary<string, object>
                {
                    ["msm"] = new
                    {
                        command = normalizedExe,
                        args = new[] { "mcp-serve", "--repo", normalizedRepo }
                    }
                }
            },
            new JsonSerializerOptions { WriteIndented = true });

        return ide.ToLowerInvariant() switch
        {
            "antigravity" => $"""
                [Antigravity]
                Config file: ~/.gemini/antigravity/mcp_config.json
                Rule file  : .agent/rules/msm.md

                {jsonBlock}
                """,

            "cursor" => $"""
                [Cursor]
                Config file: .cursor/mcp.json (or ~/.cursor/mcp.json)
                Rule file  : .cursor/rules/msm.mdc

                {jsonBlock}
                """,

            "claude" => $"""
                [Claude Code / Claude Desktop]
                CLI command:
                  claude mcp add msm -- "{normalizedExe}" mcp-serve --repo "{normalizedRepo}"

                Or add to claude_desktop_config.json (Rule file: CLAUDE.md):
                {jsonBlock}
                """,

            "codex" => $"""
                [Codex / VS Code]
                Config file: ~/.codex/config.toml (Rule file: AGENTS.md)

                [mcp_servers.msm]
                command = "{normalizedExe}"
                args = ["mcp-serve", "--repo", "{normalizedRepo}"]
                """,

            _ => string.Join(
                Environment.NewLine + Environment.NewLine,
                BuildMcpConfigSnippet("antigravity", executablePath, repoPath),
                BuildMcpConfigSnippet("cursor", executablePath, repoPath),
                BuildMcpConfigSnippet("claude", executablePath, repoPath),
                BuildMcpConfigSnippet("codex", executablePath, repoPath))
        };
    }
}
