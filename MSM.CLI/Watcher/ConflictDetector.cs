using MSM.COMMON.Dtos;
using MSM.COMMON.Enums;

namespace MSM.CLI.Watcher;

public sealed record FileConflict(string Repository, string File, IReadOnlyDictionary<string, string> Editors)
{
    public string Key => $"{Repository}|{File}|{string.Join(',', Editors.Keys.Order(StringComparer.OrdinalIgnoreCase))}".ToLowerInvariant();

    public bool Involves(string email) => Editors.ContainsKey(email.Trim());

    public string NamesExcept(string email)
        => string.Join(", ", Editors.Where(e => !string.Equals(e.Key, email.Trim(), StringComparison.OrdinalIgnoreCase)).Select(e => e.Value));
}

public static class ConflictDetector
{
    /// <summary>Files that two or more active developers are editing, or plan to edit, in the same repository.</summary>
    public static List<FileConflict> Detect(IEnumerable<DeveloperActivitySummaryDto> developers)
    {
        var files = new Dictionary<string, FileConflict>(StringComparer.OrdinalIgnoreCase);
        foreach (var dev in developers)
        {
            var email = dev.DeveloperEmail.Trim();
            if (dev.Status == ActivityStatus.Stale || email.Length == 0)
                continue;

            var repo = dev.RepositoryName.Trim();
            foreach (var path in dev.ModifiedFiles.Select(f => f.RelativePath).Concat(dev.PlannedFiles))
            {
                var file = path.Trim().Replace('\\', '/');
                while (file.StartsWith("./", StringComparison.Ordinal))
                    file = file[2..];
                file = file.TrimStart('/');
                if (file.Length == 0)
                    continue;

                var key = $"{repo}|{file}";
                if (!files.TryGetValue(key, out var entry))
                    files[key] = entry = new FileConflict(repo, file, new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase));
                ((Dictionary<string, string>)entry.Editors)[email] = string.IsNullOrWhiteSpace(dev.DeveloperName) ? email : dev.DeveloperName;
            }
        }

        return [.. files.Values.Where(f => f.Editors.Count > 1)];
    }
}
