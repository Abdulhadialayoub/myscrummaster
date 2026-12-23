using System.Text.Json;

namespace MSM.CLI.Config;

public class CliConfig
{
    public string ServerUrl { get; set; } = "http://localhost:5126";
    public string DeveloperEmail { get; set; } = string.Empty;
    public string? DeveloperName { get; set; }
    public string? PersonalAccessToken { get; set; }
    public string? ApiKey { get; set; }
    public List<string> WatchedRepositories { get; set; } = [];
}

public static class CliConfigStore
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true
    };

    public static string GetConfigPath()
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        return Path.Combine(home, ".msm", "config.json");
    }

    public static CliConfig Load()
    {
        var path = GetConfigPath();
        if (!File.Exists(path))
            return new CliConfig();

        try
        {
            var json = File.ReadAllText(path);
            return JsonSerializer.Deserialize<CliConfig>(json, JsonOptions) ?? new CliConfig();
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Warning: Could not read MSM CLI config '{path}' ({ex.Message}). Using default settings.");
            return new CliConfig();
        }
    }

    public static void Save(CliConfig config)
    {
        var path = GetConfigPath();
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
            if (!OperatingSystem.IsWindows())
            {
                File.SetUnixFileMode(
                    dir,
                    UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            }
        }

        var json = JsonSerializer.Serialize(config, JsonOptions);
        var tmpPath = $"{path}.tmp.{Guid.NewGuid():N}";
        try
        {
            File.WriteAllText(tmpPath, json);
            if (!OperatingSystem.IsWindows())
            {
                File.SetUnixFileMode(tmpPath, UnixFileMode.UserRead | UnixFileMode.UserWrite);
            }

            File.Move(tmpPath, path, overwrite: true);
        }
        catch
        {
            try
            {
                if (File.Exists(tmpPath))
                    File.Delete(tmpPath);
            }
            catch
            {
                // Ignore temp file cleanup errors
            }

            throw;
        }
    }
}
