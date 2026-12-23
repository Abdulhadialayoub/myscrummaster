namespace MSM.CLI.Config;

public static class SafeFile
{
    /// <summary>Replaces a developer's file after copying the old version to ~/.msm/backups, outside the repository so it is never committed.</summary>
    public static void Write(string path, string content)
    {
        if (File.Exists(path))
        {
            var backupDir = Path.Combine(Path.GetDirectoryName(CliConfigStore.GetConfigPath())!, "backups");
            if (OperatingSystem.IsWindows())
                Directory.CreateDirectory(backupDir);
            else
                Directory.CreateDirectory(backupDir, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            File.Copy(path, Path.Combine(backupDir, $"{DateTime.Now:yyyyMMdd-HHmmss-fff}-{Path.GetFileName(path)}"));
        }

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
    }
}
