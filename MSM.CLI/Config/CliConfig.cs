using System.Text.Json;

namespace MSM.CLI.Config;

/// <summary>One MSM server with its own account and repositories.</summary>
public class ServerProfile
{
    public string ServerUrl { get; set; } = "http://localhost:5126";
    public string DeveloperEmail { get; set; } = string.Empty;
    public string? DeveloperName { get; set; }
    public string? PersonalAccessToken { get; set; }
    public string? ApiKey { get; set; }
    public List<string> WatchedRepositories { get; set; } = [];

    public bool HasCredentials()
        => !string.IsNullOrWhiteSpace(PersonalAccessToken) || !string.IsNullOrWhiteSpace(ApiKey);

    public bool IsServer(string serverUrl)
        => string.Equals(ServerUrl.Trim().TrimEnd('/'), serverUrl.Trim().TrimEnd('/'), StringComparison.OrdinalIgnoreCase);

    internal void CopyFrom(ServerProfile other)
    {
        ServerUrl = other.ServerUrl;
        DeveloperEmail = other.DeveloperEmail;
        DeveloperName = other.DeveloperName;
        PersonalAccessToken = other.PersonalAccessToken;
        ApiKey = other.ApiKey;
        WatchedRepositories = other.WatchedRepositories;
    }
}

/// <summary>The server in use, plus the other saved servers.</summary>
public class CliConfig : ServerProfile
{
    public List<ServerProfile> OtherServers { get; set; } = [];

    /// <summary>Makes a server the one in use and keeps the previous one. An unknown address starts without an account.</summary>
    public void UseServer(string serverUrl)
    {
        if (IsServer(serverUrl))
            return;

        var next = OtherServers.Find(s => s.IsServer(serverUrl)) ?? new ServerProfile { ServerUrl = serverUrl.Trim().TrimEnd('/') };
        OtherServers.Remove(next);
        if (HasCredentials() || WatchedRepositories.Count > 0)
        {
            var previous = new ServerProfile();
            previous.CopyFrom(this);
            OtherServers.Add(previous);
        }

        CopyFrom(next);
    }

    /// <summary>Uses the server that watches this repository, so its data never goes to a different server.</summary>
    public void UseServerFor(string repositoryPath)
    {
        var owner = OtherServers.Prepend(this)
            .Select(server => (server.ServerUrl, Match: server.WatchedRepositories.Where(root => Contains(root, repositoryPath)).Select(root => root.Length).DefaultIfEmpty().Max()))
            .MaxBy(server => server.Match);
        if (owner.Match > 0)
            UseServer(owner.ServerUrl);
    }

    private static bool Contains(string root, string path)
    {
        var relative = Path.GetRelativePath(root, Path.GetFullPath(path));
        return relative != ".." && !relative.StartsWith(".." + Path.DirectorySeparatorChar) && !Path.IsPathRooted(relative);
    }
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
