using MSM.CLI.Config;

namespace MSM.CLI.Init;

public static class AgentRulesGenerator
{
    private const string BlockStart = "<!-- msm:start (managed by `msm init`, edits inside are replaced) -->";
    private const string BlockEnd = "<!-- msm:end -->";

    private const string Workflow = """
        ## Team coordination (MSM)

        This repository uses MyScrumMaster (MSM) through the `msm` MCP server so developers and AI agents do not duplicate work.

        1. **Plan**: Call `msm_get_plan` to see open tasks, and `msm_get_messages` with a task's id to read its notes. When asked to plan, write `plan.md` (`## Milestone: Name`, `### Section`, `- [ ] Task`), get the developer's approval, then call `msm_sync_plan`. For one extra task, call `msm_add_plan_item`. If this repository has no MSM project, offer to create it with `msm_create_project`.
        2. **Start**: Before editing code, call `msm_start_task` with the plan item id, or a short task description, plus the files you expect to change.
        3. **Stop on conflict**: If it returns `started: false`, or any result carries a `TEAM ALERT`, tell the developer before editing those files.
        4. **Finish**: Call `msm_update_plan_item` with `InReview` or `Done`.
        5. **Messages**: Call `msm_post_message` only when the developer asked for it. Never put source code, passwords, or tokens in tasks or messages.

        The MCP server describes every tool and when to use it. If the `msm` tools are missing, ask the developer to run `msm setup` in this folder and restart the AI tool.
        """;

    private static readonly string Block = $"{BlockStart}\n{Workflow.ReplaceLineEndings("\n").Trim()}\n{BlockEnd}\n";

    /// <summary>Creates or refreshes the MSM rules and returns the files that changed.</summary>
    public static List<string> InitializeRepository(string repoRoot)
    {
        var changed = new List<string>();

        void Save(string relativePath, Func<string?, string?> build)
        {
            var path = Path.GetFullPath(Path.Combine(repoRoot, relativePath));
            var existing = File.Exists(path) ? File.ReadAllText(path) : null;
            var content = build(existing);
            if (content is null || content == existing)
                return;
            SafeFile.Write(path, content);
            changed.Add(path);
        }

        Save(".cursor/rules/msm.mdc", _ => $"---\ndescription: Coordinate with the team through MSM before changing code\nalwaysApply: true\n---\n\n{Block}");
        Save(".agents/rules/msm.md", _ => $"---\ntrigger: always_on\n---\n\n{Block}");
        Save("AGENTS.md", MergeBlock); // Codex, OpenCode and others
        // A CLAUDE.md that imports AGENTS.md already receives the block from there.
        Save("CLAUDE.md", existing => existing?.Contains("@AGENTS.md", StringComparison.OrdinalIgnoreCase) == true
            ? null
            : MergeBlock(existing));

        return changed;
    }

    public static string MergeBlock(string? existing)
    {
        if (string.IsNullOrWhiteSpace(existing))
            return Block;

        var newLine = existing.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        var block = Block.ReplaceLineEndings(newLine);
        var start = existing.IndexOf("<!-- msm:start", StringComparison.Ordinal);
        var end = start < 0 ? -1 : existing.IndexOf(BlockEnd, start, StringComparison.Ordinal);
        if (end < 0)
            return existing.TrimEnd() + newLine + newLine + block;

        return existing[..start] + block.TrimEnd() + existing[(end + BlockEnd.Length)..];
    }
}
