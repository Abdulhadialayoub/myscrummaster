using System.Diagnostics;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using MSM.CLI.Concrete;
using MSM.CLI.Config;
using MSM.CLI.Init;
using MSM.CLI.Mcp;
using MSM.CLI.Watcher;

namespace MSM.CLI;

public static class Program
{
    public static async Task<int> Main(string[] args)
    {
        if (args.Length == 0 || args[0] is "--help" or "-h" or "help")
        {
            PrintHelp();
            if (args.Length == 0 && OwnsConsoleWindow())
                OpenTrayOrExplain();
            return 0;
        }

        var command = args[0].ToLowerInvariant();
        var options = ParseOptions(args.Skip(1).ToArray());

        return command switch
        {
            "login" => await HandleLoginAsync(options),
            "whoami" => await HandleWhoAmIAsync(),
            "status" => await HandleStatusAsync(options),
            "init" => await HandleInitAsync(options),
            "setup" => await HandleSetupAsync(options),
            "watch" => await HandleWatchAsync(options),
            "mcp-serve" => await HandleMcpServeAsync(options),
            _ => UnknownCommand(command)
        };
    }

    private static async Task<int> HandleLoginAsync(Dictionary<string, string?> options)
    {
        var config = CliConfigStore.Load();

        if (options.TryGetValue("server", out var server) && !string.IsNullOrWhiteSpace(server))
            config.UseServer(server);
        if (options.TryGetValue("token", out var token) && !string.IsNullOrWhiteSpace(token))
        {
            config.PersonalAccessToken = token.Trim();
            config.ApiKey = null;
        }
        if (options.TryGetValue("email", out var email) && !string.IsNullOrWhiteSpace(email))
            config.DeveloperEmail = email.Trim().ToLowerInvariant();
        if (options.TryGetValue("name", out var name) && !string.IsNullOrWhiteSpace(name))
            config.DeveloperName = name.Trim();
        if (options.TryGetValue("api-key", out var apiKey))
            config.ApiKey = apiKey;

        if (options.ContainsKey("token"))
        {
            try
            {
                await LoadProfileAsync(config);
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"Error verifying token with {config.ServerUrl}: {ex.Message}");
                return 1;
            }
        }
        else if (!options.ContainsKey("email") && !options.ContainsKey("api-key") && !await EnsureSignedInAsync(config))
        {
            return 1;
        }

        CliConfigStore.Save(config);
        Console.WriteLine($"Saved MSM CLI configuration to {CliConfigStore.GetConfigPath()}");
        Console.WriteLine($"  Server: {config.ServerUrl}");
        Console.WriteLine($"  Email : {config.DeveloperEmail}");
        if (!string.IsNullOrWhiteSpace(config.DeveloperName))
            Console.WriteLine($"  Name  : {config.DeveloperName}");
        Console.WriteLine($"  Auth  : {(!string.IsNullOrWhiteSpace(config.PersonalAccessToken) ? "Personal Access Token" : "API Key / Local")}");
        return 0;
    }

    /// <summary>Keeps a sign-in that still works; otherwise signs in through the website.</summary>
    private static async Task<bool> EnsureSignedInAsync(CliConfig config)
    {
        try
        {
            if (config.HasCredentials())
            {
                try
                {
                    await LoadProfileAsync(config);
                    return true;
                }
                catch (HttpRequestException ex) when (ex.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
                {
                    Console.WriteLine("Your saved sign-in no longer works.");
                }
            }

            using var timeout = new CancellationTokenSource(BrowserSignIn.TimeLimit);
            using var httpClient = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
            var token = await BrowserSignIn.RunAsync(
                new MsmApiClient(httpClient, new CliConfig { ServerUrl = config.ServerUrl }),
                config.ServerUrl, Environment.MachineName, OpenSignInPage, timeout.Token);
            if (token is null)
            {
                Console.Error.WriteLine("Sign-in was cancelled in the browser.");
                return false;
            }

            config.PersonalAccessToken = token;
            config.ApiKey = null;
            await LoadProfileAsync(config);
            CliConfigStore.Save(config);
            Console.WriteLine($"Signed in as {config.DeveloperEmail}.");
            return true;
        }
        catch (OperationCanceledException)
        {
            Console.Error.WriteLine("The sign-in took too long. Run the command again.");
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or UriFormatException)
        {
            Console.Error.WriteLine($"Could not sign in to {config.ServerUrl}: {ex.Message}");
        }

        return false;
    }

    private static async Task LoadProfileAsync(CliConfig config)
    {
        using var httpClient = new HttpClient();
        var profile = await new MsmApiClient(httpClient, config).GetMeAsync();
        config.DeveloperEmail = profile.Email;
        if (!string.IsNullOrWhiteSpace(profile.DisplayName))
            config.DeveloperName = profile.DisplayName;
    }

    private static void OpenSignInPage(string url)
    {
        Console.WriteLine("Approve the sign-in in your browser. If it did not open, go to:");
        Console.WriteLine($"  {url}");
        try
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or PlatformNotSupportedException)
        {
            // No browser here; the address above still works.
        }
    }

    private static async Task<int> HandleWhoAmIAsync()
    {
        var config = CliConfigStore.Load();
        if (string.IsNullOrWhiteSpace(config.PersonalAccessToken) && string.IsNullOrWhiteSpace(config.ApiKey))
        {
            Console.Error.WriteLine("Not authenticated with a token. Run 'msm login --server <url> --token <msm_pat_...>' first.");
            return 1;
        }

        try
        {
            using var httpClient = new HttpClient();
            var client = new MsmApiClient(httpClient, config);
            var profile = await client.GetMeAsync();
            Console.WriteLine($"Server      : {config.ServerUrl}");
            Console.WriteLine($"Email       : {profile.Email}");
            Console.WriteLine($"DisplayName : {profile.DisplayName ?? "(none)"}");
            Console.WriteLine($"Role        : {profile.Role}");
            Console.WriteLine($"AuthMethod  : {profile.AuthMethod}");
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Authentication check failed: {ex.Message}");
            return 1;
        }
    }

    private static async Task<int> HandleStatusAsync(Dictionary<string, string?> options)
    {
        var config = CliConfigStore.Load();
        var repoPath = options.GetValueOrDefault("repo") ?? Directory.GetCurrentDirectory();
        config.UseServerFor(repoPath);
        var inspector = new GitInspector();
        var repo = await inspector.InspectAsync(repoPath);

        Console.WriteLine($"Config Path   : {CliConfigStore.GetConfigPath()}");
        Console.WriteLine($"Server URL    : {config.ServerUrl}");
        Console.WriteLine($"Developer     : {(string.IsNullOrWhiteSpace(config.DeveloperEmail) ? "(not logged in)" : config.DeveloperEmail)}");
        Console.WriteLine($"Auth Mode     : {(!string.IsNullOrWhiteSpace(config.PersonalAccessToken) ? "PAT" : !string.IsNullOrWhiteSpace(config.ApiKey) ? "API Key" : "None")}");
        Console.WriteLine($"Repository    : {repo.RepositoryName} ({repo.RepoRoot})");
        Console.WriteLine($"Active Branch : {repo.Branch}");
        Console.WriteLine($"Modified Files: {repo.ModifiedFiles.Count}");
        foreach (var file in repo.ModifiedFiles)
            Console.WriteLine($"  - [{(file.IsStaged ? "staged" : "working")}] {file.RelativePath} ({file.ChangeType})");

        return 0;
    }

    private static async Task<int> HandleInitAsync(Dictionary<string, string?> options)
    {
        var repo = await new GitInspector().InspectIdentityAsync(options.GetValueOrDefault("repo") ?? Directory.GetCurrentDirectory());
        RepositorySetup.WriteRules(repo, Console.Out);
        Console.WriteLine();
        Console.WriteLine("Next: run 'msm setup' to connect your AI tools to MSM.");
        return 0;
    }

    private static async Task<int> HandleSetupAsync(Dictionary<string, string?> options)
    {
        var ide = options.GetValueOrDefault("ide") ?? "all";
        var isAll = string.Equals(ide, "all", StringComparison.OrdinalIgnoreCase);
        if (!isAll && !McpConfigFile.SupportedIdes.Contains(ide, StringComparer.OrdinalIgnoreCase))
        {
            Console.Error.WriteLine($"Unknown --ide '{ide}'. Use {string.Join(", ", McpConfigFile.SupportedIdes)}, or all.");
            return 1;
        }

        var exePath = Environment.ProcessPath ?? "msm";
        if (string.Equals(Path.GetFileNameWithoutExtension(exePath), "dotnet", StringComparison.OrdinalIgnoreCase))
            exePath = "msm";

        var repoPath = options.GetValueOrDefault("repo") ?? Directory.GetCurrentDirectory();
        if (!Directory.Exists(repoPath))
        {
            Console.Error.WriteLine($"Folder '{repoPath}' was not found. Pass your project folder with --repo.");
            return 1;
        }

        var config = CliConfigStore.Load();
        if (options.GetValueOrDefault("server") is { } server)
            config.UseServer(server);
        else
            config.UseServerFor(repoPath);

        var setup = await RepositorySetup.PlanAsync(repoPath, isAll ? McpConfigFile.SupportedIdes : [ide], exePath);
        using var httpClient = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        MsmApiClient? api = null;
        var needsProject = false;
        if (await EnsureSignedInAsync(config))
        {
            api = new MsmApiClient(httpClient, config);
            try
            {
                needsProject = !await RepositorySetup.HasProjectAsync(api, setup.Repo.RepositoryName);
            }
            catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or JsonException)
            {
                Console.Error.WriteLine($"Could not read your projects: {ex.Message}");
                api = null;
            }
        }

        Console.WriteLine();
        Console.WriteLine(setup.Describe());
        if (api is not null)
        {
            Console.WriteLine($"Server: {config.ServerUrl}, signed in as {config.DeveloperEmail}");
            Console.WriteLine($"Project '{setup.Repo.RepositoryName}': {(needsProject ? "will be created" : "already connected")}");
        }

        if (!options.ContainsKey("yes"))
        {
            Console.Write("Apply these changes? [y/N] ");
            var answer = Console.ReadLine()?.Trim();
            if (!string.Equals(answer, "y", StringComparison.OrdinalIgnoreCase)
                && !string.Equals(answer, "yes", StringComparison.OrdinalIgnoreCase))
            {
                Console.WriteLine();
                Console.WriteLine("No files were changed. Use --yes to apply without this question.");
                return 1;
            }
        }

        setup.Apply(Console.Out);
        if (api is null)
        {
            Console.Error.WriteLine("The files are ready, but this repository is not connected to a project. Run 'msm setup' again to sign in.");
            return 1;
        }

        // Later commands and the tray app then use this server for the repository.
        config.WatchRepository(setup.Repo.RepoRoot);
        CliConfigStore.Save(config);
        if (needsProject)
        {
            var (created, message) = await RepositorySetup.CreateProjectAsync(api, setup.Repo.RepositoryName);
            (created ? Console.Out : Console.Error).WriteLine(message);
            if (!created)
                return 1;
        }

        Console.WriteLine("""

            Then ask your AI, for example:
              "What is open in our MSM plan?"
              "Turn notes.md into our MSM plan."

            Your AI learns the MSM tools from the 'msm' server itself; the rules file tells it when to use them.
            """);
        return 0;
    }

    private static async Task<int> HandleWatchAsync(Dictionary<string, string?> options)
    {
        var config = CliConfigStore.Load();
        var repoPath = options.GetValueOrDefault("repo") ?? Directory.GetCurrentDirectory();
        config.UseServerFor(repoPath);
        if (string.IsNullOrWhiteSpace(config.DeveloperEmail) && string.IsNullOrWhiteSpace(config.PersonalAccessToken))
        {
            Console.Error.WriteLine("Error: Not logged in. Run 'msm login --server <url> --token <msm_pat_...>' first.");
            return 1;
        }

        using var cts = new CancellationTokenSource();
        Console.CancelKeyPress += (_, e) =>
        {
            e.Cancel = true;
            cts.Cancel();
        };

        using var httpClient = new HttpClient();
        var apiClient = new MsmApiClient(httpClient, config);
        var watcher = new RepoWatcherService(repoPath, config, new GitInspector(), apiClient, Console.Out);

        try
        {
            await watcher.RunAsync(cts.Token);
        }
        catch (OperationCanceledException)
        {
            Console.WriteLine("[msm-watch] Stopped.");
        }

        return 0;
    }

    private static async Task<int> HandleMcpServeAsync(Dictionary<string, string?> options)
    {
        Console.InputEncoding = new UTF8Encoding(false);
        Console.OutputEncoding = new UTF8Encoding(false);

        var config = CliConfigStore.Load();
        var repoPath = options.GetValueOrDefault("repo") ?? Directory.GetCurrentDirectory();
        config.UseServerFor(repoPath);
        var noWatch = options.ContainsKey("no-watch");

        using var cts = new CancellationTokenSource();
        using var httpClient = new HttpClient();
        var inspector = new GitInspector();
        var apiClient = new MsmApiClient(httpClient, config);

        Task? watcherTask = null;
        McpStdioServer? mcpServer = null;
        var watcher = new RepoWatcherService(repoPath, config, inspector, apiClient, Console.Error, getAgent: () => mcpServer!.Agent);
        mcpServer = new McpStdioServer(
            repoPath, config, inspector, apiClient, announceWork: token => watcher.SyncOnceAsync(repoPath, token));

        if (!noWatch && (!string.IsNullOrWhiteSpace(config.DeveloperEmail) || !string.IsNullOrWhiteSpace(config.PersonalAccessToken)))
        {
            watcherTask = Task.Run(async () =>
            {
                try
                {
                    await watcher.RunAsync(cts.Token);
                }
                catch (OperationCanceledException)
                {
                }
            }, cts.Token);
        }

        await mcpServer.RunAsync(cts.Token);

        await cts.CancelAsync();
        if (watcherTask is not null)
        {
            try { await watcherTask; }
            catch (OperationCanceledException) { }
        }

        return 0;
    }

    private static Dictionary<string, string?> ParseOptions(string[] args)
    {
        var result = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < args.Length; i++)
        {
            var token = args[i];
            if (!token.StartsWith("--", StringComparison.Ordinal))
                continue;

            var key = token[2..];
            if (i + 1 < args.Length && !args[i + 1].StartsWith("--", StringComparison.Ordinal))
            {
                result[key] = args[i + 1];
                i++;
            }
            else
            {
                result[key] = null;
            }
        }
        return result;
    }

    /// <summary>True when msm.exe was opened with a double-click, so its window closes as soon as it ends.</summary>
    private static bool OwnsConsoleWindow()
        => OperatingSystem.IsWindows() && !Console.IsInputRedirected && GetConsoleProcessList(new uint[2], 2) == 1;

    [DllImport("kernel32.dll")]
    private static extern uint GetConsoleProcessList(uint[] processIds, uint count);

    private static void OpenTrayOrExplain()
    {
        var trayPath = Path.Combine(AppContext.BaseDirectory, "msm-tray.exe");
        if (File.Exists(trayPath))
        {
            Process.Start(new ProcessStartInfo(trayPath) { UseShellExecute = true });
            return;
        }

        Console.WriteLine();
        Console.WriteLine("msm.exe runs from a terminal and is used by your AI tools. For an app with a window, download msm-tray.exe.");
        Console.WriteLine("Press any key to close.");
        Console.ReadKey(intercept: true);
    }

    private static int UnknownCommand(string command)
    {
        Console.Error.WriteLine($"Unknown command '{command}'.");
        PrintHelp();
        return 1;
    }

    private static void PrintHelp()
    {
        Console.WriteLine("""
            MyScrumMaster (MSM) — AI Team Project Hub CLI

            Usage:
              msm login [--server <url>] [--token <msm_pat_...>]
              msm login --server <url> --email <email> [--name <name>] [--api-key <key>]
              msm whoami
              msm init [--repo <path>]
              msm setup [--ide antigravity|cursor|claude|codex|opencode|all] [--repo <path>] [--server <url>] [--yes]
              msm status [--repo <path>]
              msm watch [--repo <path>]
              msm mcp-serve [--repo <path>] [--no-watch]
            """);
    }
}
