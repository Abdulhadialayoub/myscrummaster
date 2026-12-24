using System.Text.Json;

namespace MSM.CLI.Mcp;

/// <summary>The "import_plan" prompt: the developer picks it in the AI tool to turn any plan or notes into milestones and tasks.</summary>
public static class PlanPrompt
{
    private const string Name = "import_plan";
    private const string Description = "Turn a plan or notes file into milestones and tasks, then send them to the shared plan.";

    public static object List() => new
    {
        prompts = new[]
        {
            new
            {
                name = Name,
                description = Description,
                arguments = new[] { new { name = "file", description = "Plan or notes file in the repository. Default: plan.md", required = false } }
            }
        }
    };

    /// <returns>Null when the client asks for a prompt that does not exist.</returns>
    public static object? Get(JsonElement parameters)
    {
        if (parameters.ValueKind != JsonValueKind.Object
            || !parameters.TryGetProperty("name", out var name)
            || name.ValueKind != JsonValueKind.String
            || name.GetString() != Name)
        {
            return null;
        }

        var file = parameters.TryGetProperty("arguments", out var arguments)
            && arguments.ValueKind == JsonValueKind.Object
            && arguments.TryGetProperty("file", out var value)
            && value.ValueKind == JsonValueKind.String
            && !string.IsNullOrWhiteSpace(value.GetString())
                ? value.GetString()!.Trim()
                : "plan.md";

        // The website has the same rules for people who import by hand: MSM.WEB/src/lib/markdownPlan.ts.
        var text = $"""
            Read `{file}` in this repository and turn it into a clean plan for MyScrumMaster.

            1. Keep only work that someone can do and finish. Leave out notes, explanations, ideas without a decision, and duplicates.
            2. Group the tasks: `## Milestone: Name`, then `### Section`, then one line per task: `- [ ] [High] Short task title`.
            3. Use `[ ]` for to do, `[/]` for in progress and `[x]` for done. Priority is Critical, High, Medium or Low. Add file paths in backticks only when the text names them.
            4. Do not invent tasks. List anything unclear separately and ask me about it.
            5. Show me the result and wait for my approval. Then save it as `plan.md`, asking first if that would replace other text, and call `msm_sync_plan`.
            """;
        return new { description = Description, messages = new[] { new { role = "user", content = new { type = "text", text } } } };
    }
}
