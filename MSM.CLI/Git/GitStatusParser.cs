using MSM.COMMON.Dtos;

namespace MSM.CLI.Git;

public sealed record GitStatusSnapshot(string Branch, List<ActiveFileDto> ModifiedFiles);

public static class GitStatusParser
{
    public static GitStatusSnapshot Parse(string output, DateTime utcNow)
    {
        var branch = "HEAD";
        var files = new List<ActiveFileDto>();

        if (string.IsNullOrWhiteSpace(output))
            return new GitStatusSnapshot(branch, files);

        using var reader = new StringReader(output);
        string? line;
        while ((line = reader.ReadLine()) is not null)
        {
            if (line.StartsWith("# branch.head ", StringComparison.Ordinal))
            {
                var parsedBranch = line["# branch.head ".Length..].Trim();
                if (!string.IsNullOrWhiteSpace(parsedBranch))
                    branch = parsedBranch;
                continue;
            }

            if (line.StartsWith("1 ", StringComparison.Ordinal))
            {
                // 1 <XY> <sub> <mH> <mI> <mW> <hH> <hI> <path>
                var parts = line.Split(' ', 9, StringSplitOptions.None);
                if (parts.Length == 9)
                {
                    var xy = parts[1];
                    var path = parts[8].Trim();
                    var isStaged = xy.Length >= 1 && xy[0] != '.';
                    var changeType = MapChangeType(xy);
                    files.Add(new ActiveFileDto(path, utcNow, isStaged, changeType));
                }
            }
            else if (line.StartsWith("2 ", StringComparison.Ordinal))
            {
                // 2 <XY> <sub> <mH> <mI> <mW> <hH> <hI> <X><score> <path><sep><origPath>
                var parts = line.Split(' ', 10, StringSplitOptions.None);
                if (parts.Length == 10)
                {
                    var xy = parts[1];
                    var pathSegment = parts[9];
                    var tabIdx = pathSegment.IndexOf('\t');
                    var path = (tabIdx >= 0 ? pathSegment[..tabIdx] : pathSegment).Trim();
                    var isStaged = xy.Length >= 1 && xy[0] != '.';
                    files.Add(new ActiveFileDto(path, utcNow, isStaged, "renamed"));
                }
            }
            else if (line.StartsWith("? ", StringComparison.Ordinal))
            {
                var path = line[2..].Trim();
                if (!string.IsNullOrWhiteSpace(path))
                    files.Add(new ActiveFileDto(path, utcNow, false, "untracked"));
            }
            else if (line.StartsWith("u ", StringComparison.Ordinal))
            {
                var parts = line.Split(' ', 11, StringSplitOptions.None);
                if (parts.Length == 11)
                    files.Add(new ActiveFileDto(parts[10].Trim(), utcNow, false, "conflicted"));
            }
        }

        return new GitStatusSnapshot(branch, files);
    }

    private static string MapChangeType(string xy)
    {
        if (xy.Contains('A')) return "added";
        if (xy.Contains('D')) return "deleted";
        if (xy.Contains('R')) return "renamed";
        return "modified";
    }
}
