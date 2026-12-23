using System.Text.RegularExpressions;

namespace MSM.CLI.Mcp;

public static partial class PlanFileReader
{
    /// <summary>Returns only headings and checklist lines, so notes and code in the plan never leave the machine.</summary>
    public static async Task<string> ReadTaskLinesAsync(
        string repoRoot,
        string relativePath,
        CancellationToken cancellationToken = default)
    {
        var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(repoRoot)) + Path.DirectorySeparatorChar;
        var fullPath = Path.GetFullPath(Path.Combine(root, relativePath));
        if (!fullPath.StartsWith(root, StringComparison.OrdinalIgnoreCase)
            || !fullPath.EndsWith(".md", StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException("The plan must be a .md file inside the repository.");
        }

        if (!File.Exists(fullPath))
            throw new FileNotFoundException($"Plan file '{relativePath}' was not found in the repository.");

        var kept = new List<string>();
        var inCodeBlock = false;
        foreach (var line in await File.ReadAllLinesAsync(fullPath, cancellationToken))
        {
            var trimmed = line.Trim();
            if (trimmed.StartsWith("```", StringComparison.Ordinal))
                inCodeBlock = !inCodeBlock;
            else if (!inCodeBlock && PlanLineRegex().IsMatch(trimmed))
                kept.Add(trimmed);
        }

        return kept.Count > 0
            ? string.Join('\n', kept)
            : throw new ArgumentException($"'{relativePath}' has no '- [ ] Task' lines.");
    }

    [GeneratedRegex(@"^(?:#{1,6}\s+|[-*]\s*\[[ xX/~]\]\s+)\S")]
    private static partial Regex PlanLineRegex();
}
