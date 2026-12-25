using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace MSM.CLI.Init;

/// <summary>The project-level MCP config file of one AI tool, with the content it needs to start MSM.</summary>
/// <param name="NewContent">Null when the existing file cannot be edited safely; see <paramref name="Problem"/>.</param>
public sealed partial record McpConfigFile(string Ide, string FullPath, string? OldContent, string? NewContent, string? Problem)
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    // Project files only, so setup never touches the settings of the developer's other projects.
    private static readonly Dictionary<string, string[]> CandidatePaths = new(StringComparer.OrdinalIgnoreCase)
    {
        ["antigravity"] = [".agents/mcp_config.json"],
        ["cursor"] = [".cursor/mcp.json"],
        ["claude"] = [".mcp.json"],
        ["codex"] = [".codex/config.toml"],
        ["opencode"] = ["opencode.json", "opencode.jsonc", ".opencode/opencode.json", ".opencode/opencode.jsonc"]
    };

    public static IReadOnlyCollection<string> SupportedIdes => CandidatePaths.Keys;

    public bool NeedsWrite => NewContent is not null && NewContent != OldContent;

    public bool IsConnected => NewContent is not null && NewContent == OldContent;

    public static McpConfigFile Plan(string ide, string repoRoot, string executablePath)
    {
        var paths = CandidatePaths[ide].Select(p => Path.GetFullPath(Path.Combine(repoRoot, p))).ToList();
        var fullPath = paths.Find(File.Exists) ?? paths[0];
        var oldContent = File.Exists(fullPath) ? File.ReadAllText(fullPath) : null;
        try
        {
            return new McpConfigFile(ide, fullPath, oldContent, BuildContent(ide, oldContent, repoRoot, executablePath), null);
        }
        catch (Exception ex) when (ex is JsonException or FormatException or ArgumentException)
        {
            return new McpConfigFile(ide, fullPath, oldContent, null, ex.Message);
        }
    }

    public static string BuildContent(string ide, string? existing, string repoRoot, string executablePath)
    {
        var command = executablePath.Replace('\\', '/');
        var args = new[] { "mcp-serve", "--repo", repoRoot.Replace('\\', '/') };
        return ide.ToLowerInvariant() switch
        {
            "codex" => MergeToml(existing, command, args),
            "opencode" => MergeJson(existing, ["mcp", "servers"], new JsonObject
            {
                ["type"] = "local",
                ["command"] = ToJsonArray([command, .. args])
            }),
            _ => MergeJson(existing, ["mcpServers"], new JsonObject
            {
                ["command"] = command,
                ["args"] = ToJsonArray(args)
            })
        };
    }

    private static string MergeJson(string? existing, string[] parentPath, JsonObject server)
    {
        // Strict parsing on purpose: rewriting a file that has comments would silently delete them.
        JsonObject root;
        try
        {
            root = string.IsNullOrWhiteSpace(existing)
                ? []
                : JsonNode.Parse(existing) as JsonObject ?? throw new FormatException("The file is not a JSON object.");
        }
        catch (JsonException)
        {
            throw new FormatException("The file has comments or is not valid JSON.");
        }

        var parent = root;
        foreach (var key in parentPath)
        {
            if (parent[key] is null)
                parent[key] = new JsonObject();
            parent = parent[key] as JsonObject ?? throw new FormatException($"'{key}' is not a JSON object.");
        }

        if (JsonNode.DeepEquals(parent["msm"], server))
            return existing!;

        parent["msm"] = server;
        return root.ToJsonString(JsonOptions) + "\n";
    }

    private static string MergeToml(string? existing, string command, string[] args)
    {
        // JSON string escapes are also valid in TOML basic strings.
        var block = $"[mcp_servers.msm]\ncommand = {Quote(command)}\nargs = [{string.Join(", ", args.Select(Quote))}]\n";
        if (string.IsNullOrWhiteSpace(existing))
            return block;
        if (existing.ReplaceLineEndings("\n").Contains(block, StringComparison.Ordinal))
            return existing;
        // shortcut: an existing but different msm entry is left to the developer, parse TOML properly if this comes up often.
        if (ExistingTomlEntryRegex().IsMatch(existing))
            throw new FormatException("It may already define a different 'msm' server.");
        return existing.TrimEnd() + "\n\n" + block;
    }

    private static string Quote(string value) => JsonSerializer.Serialize(value, JsonOptions);

    private static JsonArray ToJsonArray(string[] values)
        => new([.. values.Select(v => (JsonNode?)JsonValue.Create(v))]);

    [GeneratedRegex(@"^\s*(?:\[\s*mcp_servers\s*\.\s*[""']?msm[""']?\s*[\].]|\[\s*mcp_servers\s*\]|mcp_servers\s*[.=])", RegexOptions.Multiline)]
    private static partial Regex ExistingTomlEntryRegex();
}
