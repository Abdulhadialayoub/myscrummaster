namespace MSM.TRAY.Concrete;

/// <summary>Moves a downloaded msm-tray.exe to a permanent folder, the same way as install.ps1.</summary>
internal static class AppInstaller
{
    private const string TrayName = "msm-tray.exe";

    public static string DefaultFolder { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MSM", "bin");

    /// <summary>A program built from source, or one that already runs from its folder, needs no install.</summary>
    public static bool IsNeeded(string? chosenFolder)
        => !File.Exists(Path.Combine(AppContext.BaseDirectory, "msm-tray.dll"))
            && !IsThisFolder(DefaultFolder)
            && (chosenFolder is null || !IsThisFolder(chosenFolder));

    /// <returns>The installed program.</returns>
    public static string Install(string folder)
    {
        Directory.CreateDirectory(folder);
        var target = Path.Combine(folder, TrayName);
        if (!IsThisFolder(folder))
        {
            File.Copy(Environment.ProcessPath!, target, overwrite: true);
            var cli = Path.Combine(AppContext.BaseDirectory, "msm.exe");
            if (File.Exists(cli))
                File.Copy(cli, Path.Combine(folder, "msm.exe"), overwrite: true);
        }
        CreateShortcut(target);
        return target;
    }

    private static void CreateShortcut(string target)
    {
        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell", throwOnError: true)!)!;
        var shortcut = shell.CreateShortcut(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "MyScrumMaster Tray.lnk"));
        shortcut.TargetPath = target;
        shortcut.Save();
    }

    private static bool IsThisFolder(string folder)
        => string.Equals(
            Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder)),
            Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory),
            StringComparison.OrdinalIgnoreCase);
}
