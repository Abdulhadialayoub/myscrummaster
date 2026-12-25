using System.Text.Json;
using System.Text.Json.Serialization;

namespace MSM.CLI.Config;

/// <summary>One MSM server with its own account and repositories.</summary>
public class ServerProfile
{
    public string ServerUrl { get; set; } = "http://localhost:5126";
    public string DeveloperEmail { get; set; } = string.Empty;
    public string? DeveloperName { get; set; }
    [JsonConverter(typeof(ProtectedStringConverter))]
    public string? PersonalAccessToken { get; set; }
    [JsonConverter(typeof(ProtectedStringConverter))]
    public string? ApiKey { get; set; }
    public List<string> WatchedRepositories { get; set; } = [];

    public bool HasCredentials()
        => !string.IsNullOrWhiteSpace(PersonalAccessToken) || !string.IsNullOrWhiteSpace(ApiKey);

    public bool IsServer(string serverUrl)
        => string.Equals(ServerUrl.Trim().TrimEnd('/'), serverUrl.Trim().TrimEnd('/'), StringComparison.OrdinalIgnoreCase);

    /// <summary>Removes the account and its repositories, so the next account starts empty. Only the address stays.</summary>
    public void SignOut() => CopyFrom(new ServerProfile { ServerUrl = ServerUrl });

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

    /// <summary>Whether the tray shows news of the team's work.</summary>
    public bool TeamSummary { get; set; } = true;

    /// <summary>Shows team news when it happens. Otherwise one summary comes every 10 minutes.</summary>
    public bool TeamNewsAtOnce { get; set; } = true;

    /// <summary>Whether the tray's notifications show what a message says. Otherwise only who wrote it and where.</summary>
    public bool ShowMessageText { get; set; } = true;

    /// <summary>Whether the tray's team chat shows the projects in full, or only their initials.</summary>
    public bool ChatShowsProjects { get; set; } = true;

    /// <summary>Whether the tray's team chat shows who is online in full, or only their initials.</summary>
    public bool ChatShowsOnline { get; set; } = true;

    /// <summary>The tray's first-run guide was finished or skipped.</summary>
    public bool SetupGuideDone { get; set; }

    /// <summary>Folder that the user chose for the tray app, when it is not the default one.</summary>
    public string? InstallFolder { get; set; }

    /// <summary>Days between the tray's checks for a new version. 0 stays on the installed version.</summary>
    public int UpdateCheckDays { get; set; } = 7;

    /// <summary>Saved, so a tray that starts every morning still waits the chosen time.</summary>
    public DateTime? LastUpdateCheckUtc { get; set; }

    public bool IsUpdateCheckDue(DateTime nowUtc)
        => UpdateCheckDays > 0
            // A later date means that the clock of the computer was wrong.
            && (LastUpdateCheckUtc is not { } last || last > nowUtc || (nowUtc - last).TotalDays >= UpdateCheckDays);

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

    /// <summary>Adds the repository to the server in use and removes it from the others.</summary>
    public void WatchRepository(string repositoryRoot)
    {
        var root = Path.GetFullPath(repositoryRoot);
        foreach (var server in OtherServers)
            server.WatchedRepositories.RemoveAll(path => path.Equals(root, StringComparison.OrdinalIgnoreCase));
        if (!WatchedRepositories.Contains(root, StringComparer.OrdinalIgnoreCase))
            WatchedRepositories.Add(root);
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
            var config = JsonSerializer.Deserialize<CliConfig>(json, JsonOptions) ?? new CliConfig();
            if (OperatingSystem.IsWindows() && HasPlainSecret(config, json))
                TryEncryptFile(config);
            return config;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Warning: Could not read MSM CLI config '{path}' ({ex.Message}). Using default settings.");
            return new CliConfig();
        }
    }

    private static bool HasPlainSecret(CliConfig config, string json)
        => config.OtherServers.Prepend(config)
            .SelectMany(server => new[] { server.PersonalAccessToken, server.ApiKey })
            .Any(secret => !string.IsNullOrEmpty(secret) && json.Contains(secret, StringComparison.Ordinal));

    private static void TryEncryptFile(CliConfig config)
    {
        try
        {
            Save(config);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"Warning: Could not encrypt the saved token yet ({ex.Message}).");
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
