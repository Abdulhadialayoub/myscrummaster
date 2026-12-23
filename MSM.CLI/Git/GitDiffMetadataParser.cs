using System.Text.RegularExpressions;

namespace MSM.CLI.Git;

public sealed record FileDiffStats(int LinesAdded, int LinesDeleted);

public static partial class GitDiffMetadataParser
{
    private static readonly HashSet<string> ControlFlowKeywords = new(StringComparer.OrdinalIgnoreCase)
    {
        "if", "else", "for", "foreach", "while", "switch", "catch", "using", "lock",
        "return", "throw", "sizeof", "typeof", "nameof", "when", "fixed", "checked",
        "unchecked", "await", "new", "yield", "case", "do"
    };

    public static Dictionary<string, FileDiffStats> ParseNumstat(string numstatOutput)
    {
        var result = new Dictionary<string, FileDiffStats>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(numstatOutput))
            return result;

        using var reader = new StringReader(numstatOutput);
        string? line;
        while ((line = reader.ReadLine()) is not null)
        {
            var parts = line.Split('\t');
            if (parts.Length < 3)
                continue;

            var path = NormalizeRenamedPath(parts[^1].Trim().Replace('\\', '/'));
            if (string.IsNullOrWhiteSpace(path))
                continue;

            var added = int.TryParse(parts[0], out var a) ? a : 0;
            var deleted = int.TryParse(parts[1], out var d) ? d : 0;

            if (result.TryGetValue(path, out var existing))
                result[path] = new FileDiffStats(existing.LinesAdded + added, existing.LinesDeleted + deleted);
            else
                result[path] = new FileDiffStats(added, deleted);
        }

        return result;
    }

    public static Dictionary<string, List<string>> ParseTouchedSymbols(string unifiedDiffZeroOutput)
    {
        var result = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(unifiedDiffZeroOutput))
            return result;

        string? currentFile = null;
        using var reader = new StringReader(unifiedDiffZeroOutput);
        string? line;
        while ((line = reader.ReadLine()) is not null)
        {
            if (line.StartsWith("diff --git ", StringComparison.Ordinal)
                || string.Equals(line, "+++ /dev/null", StringComparison.Ordinal))
            {
                currentFile = null;
                continue;
            }

            if (line.StartsWith("+++ b/", StringComparison.Ordinal))
            {
                currentFile = line["+++ b/".Length..].Trim().Replace('\\', '/');
                continue;
            }

            if (currentFile is null || !line.StartsWith("@@ ", StringComparison.Ordinal))
                continue;

            var secondMarker = line.IndexOf("@@", 3, StringComparison.Ordinal);
            if (secondMarker < 0)
                continue;

            var header = line[(secondMarker + 2)..].Trim();
            var symbol = ExtractSymbolName(header);
            if (string.IsNullOrWhiteSpace(symbol))
                continue;

            if (!result.TryGetValue(currentFile, out var list))
            {
                list = [];
                result[currentFile] = list;
            }

            if (!list.Contains(symbol, StringComparer.OrdinalIgnoreCase) && list.Count < 12)
                list.Add(symbol);
        }

        return result;
    }

    private static string NormalizeRenamedPath(string rawPath)
    {
        if (!rawPath.Contains(" => ", StringComparison.Ordinal))
            return rawPath;

        var openBrace = rawPath.IndexOf('{');
        var closeBrace = rawPath.IndexOf('}');
        if (openBrace >= 0 && closeBrace > openBrace)
        {
            var prefix = rawPath[..openBrace];
            var suffix = rawPath[(closeBrace + 1)..];
            var inner = rawPath[(openBrace + 1)..closeBrace];
            var arrowIndex = inner.IndexOf(" => ", StringComparison.Ordinal);
            if (arrowIndex >= 0)
            {
                var destinationPart = inner[(arrowIndex + 4)..];
                return $"{prefix}{destinationPart}{suffix}".Replace("//", "/", StringComparison.Ordinal).TrimStart('/');
            }
        }

        var plainArrow = rawPath.IndexOf(" => ", StringComparison.Ordinal);
        return plainArrow >= 0 ? rawPath[(plainArrow + 4)..].Trim() : rawPath;
    }

    private static string? ExtractSymbolName(string header)
    {
        if (string.IsNullOrWhiteSpace(header))
            return null;

        var funcMatch = FunctionNameRegex().Match(header);
        if (funcMatch.Success && !ControlFlowKeywords.Contains(funcMatch.Groups[1].Value))
            return funcMatch.Groups[1].Value;

        var typeMatch = TypeNameRegex().Match(header);
        if (typeMatch.Success && !ControlFlowKeywords.Contains(typeMatch.Groups[1].Value))
            return typeMatch.Groups[1].Value;

        return null;
    }

    [GeneratedRegex(@"([A-Za-z_][A-Za-z0-9_]*)\s*\(")]
    private static partial Regex FunctionNameRegex();

    [GeneratedRegex(@"\b(?:class|record|interface|struct|enum|namespace|function|const|export)\s+([A-Za-z_][A-Za-z0-9_]*)")]
    private static partial Regex TypeNameRegex();
}
