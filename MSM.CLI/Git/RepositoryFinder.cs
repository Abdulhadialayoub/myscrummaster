namespace MSM.CLI.Git;

/// <summary>Finds Git repositories by folder name only; no file is opened.</summary>
public static class RepositoryFinder
{
    private static readonly HashSet<string> SkippedFolders = new(StringComparer.OrdinalIgnoreCase)
    {
        "node_modules", "bin", "obj", "packages", "dist", "build", "Windows", "Program Files", "Program Files (x86)", "Users"
    };

    private static readonly EnumerationOptions Visible = new()
    {
        IgnoreInaccessible = true,
        AttributesToSkip = FileAttributes.Hidden | FileAttributes.System
    };

    /// <summary>The user's own folder, and the top folders of every local drive.</summary>
    public static IEnumerable<(string Folder, int Depth)> DefaultRoots()
        => DriveInfo.GetDrives()
            .Where(drive => drive.DriveType == DriveType.Fixed && drive.IsReady)
            .Select(drive => (drive.RootDirectory.FullName, 3))
            .Prepend((Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), 5));

    /// <summary>Looks at near folders first. When cancelled, returns what it found so far.</summary>
    public static List<string> Find(IEnumerable<(string Folder, int Depth)> roots, CancellationToken cancellationToken = default)
    {
        var found = new List<string>();
        var queue = new Queue<(string Folder, int Depth)>(roots);
        while (queue.Count > 0 && !cancellationToken.IsCancellationRequested)
        {
            var (folder, depth) = queue.Dequeue();
            // .git is a file in worktrees and submodules.
            if (Path.Exists(Path.Combine(folder, ".git")))
            {
                found.Add(folder);
                continue;
            }

            if (depth == 0)
                continue;

            try
            {
                foreach (var child in Directory.EnumerateDirectories(folder, "*", Visible))
                {
                    var name = Path.GetFileName(child);
                    if (!name.StartsWith('.') && !SkippedFolders.Contains(name))
                        queue.Enqueue((child, depth - 1));
                }
            }
            catch (IOException)
            {
                // A folder that disappeared or a cloud folder that is offline.
            }
        }

        return [.. found.Distinct(StringComparer.OrdinalIgnoreCase)];
    }
}
