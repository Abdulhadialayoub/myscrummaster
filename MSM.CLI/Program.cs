using System.Text;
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
            config.ServerUrl = server.Trim();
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

        if (!string.IsNullOrWhiteSpace(config.PersonalAccessToken))
        {
            try
            {
                using var httpClient = new HttpClient();
                var client = new BrainApiClient(httpClient, config);
                var profile = await client.GetMeAsync();
                config.DeveloperEmail = profile.Email;
                if (!string.IsNullOrWhiteSpace(profile.DisplayName))
                    config.DeveloperName = profile.DisplayName;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"Error verifying token with {config.ServerUrl}: {ex.Message}");
                return 1;
            }
        }
        else if (string.IsNullOrWhiteSpace(config.DeveloperEmail))
        {
            Console.Error.WriteLine("Error: Provide --token <msm_pat_...> or --email <email>.");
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
            var client = new BrainApiClient(httpClient, config);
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

    private static async Task<List<string>> InitializeRepositoryAsync(string repoPath)
    {
        var created = AgentRulesGenerator.InitializeRepository(repoPath);
        var repo = await new GitInspector().InspectIdentityAsync(repoPath);
        var linkPath = Path.GetFullPath(Path.Combine(repo.RepoRoot, GitInspector.RepositoryLinkFile));
        if (!File.Exists(linkPath))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(linkPath)!);
            await File.WriteAllTextAsync(linkPath, repo.RepositoryName + "\n");
            created.Add(linkPath);
        }

        return created;
    }

    private static async Task<int> HandleInitAsync(Dictionary<string, string?> options)
    {
        var repoPath = options.GetValueOrDefault("repo") ?? Directory.GetCurrentDirectory();
        var created = await InitializeRepositoryAsync(repoPath);

        if (created.Count == 0)
        {
            Console.WriteLine("Agent rule files already exist (.agent/rules, .cursor/rules, AGENTS.md, CLAUDE.md).");
        }
        else
        {
            Console.WriteLine("Created AI agent coordination rule files:");
            foreach (var file in created)
                Console.WriteLine($"  + {file}");
        }

        Console.WriteLine();
        var exePath = Environment.ProcessPath ?? "msm";
        Console.WriteLine(AgentRulesGenerator.BuildMcpConfigSnippet("antigravity", exePath, repoPath));
        return 0;
    }

    private static async Task<int> HandleSetupAsync(Dictionary<string, string?> options)
    {
        var repoPath = options.GetValueOrDefault("repo") ?? Directory.GetCurrentDirectory();
        var ide = options.GetValueOrDefault("ide") ?? "all";
        var created = await InitializeRepositoryAsync(repoPath);

        if (created.Count > 0)
        {
            Console.WriteLine("Created AI agent coordination rule files:");
            foreach (var file in created)
                Console.WriteLine($"  + {file}");
            Console.WriteLine();
        }

        var exePath = Environment.ProcessPath ?? "msm";
        if (exePath.EndsWith("dotnet.exe", StringComparison.OrdinalIgnoreCase)
            || exePath.EndsWith("dotnet", StringComparison.OrdinalIgnoreCase))
        {
            exePath = "msm";
        }

        Console.WriteLine(AgentRulesGenerator.BuildMcpConfigSnippet(ide, exePath, repoPath));
        return 0;
    }

    private static async Task<int> HandleWatchAsync(Dictionary<string, string?> options)
    {
        var config = CliConfigStore.Load();
        if (string.IsNullOrWhiteSpace(config.DeveloperEmail) && string.IsNullOrWhiteSpace(config.PersonalAccessToken))
        {
            Console.Error.WriteLine("Error: Not logged in. Run 'msm login --server <url> --token <msm_pat_...>' first.");
            return 1;
        }

        var repoPath = options.GetValueOrDefault("repo") ?? Directory.GetCurrentDirectory();
        using var cts = new CancellationTokenSource();
        Console.CancelKeyPress += (_, e) =>
        {
            e.Cancel = true;
            cts.Cancel();
        };

        using var httpClient = new HttpClient();
        var apiClient = new BrainApiClient(httpClient, config);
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
        var noWatch = options.ContainsKey("no-watch");

        using var cts = new CancellationTokenSource();
        using var httpClient = new HttpClient();
        var inspector = new GitInspector();
        var apiClient = new BrainApiClient(httpClient, config);

        Task? watcherTask = null;
        if (!noWatch && (!string.IsNullOrWhiteSpace(config.DeveloperEmail) || !string.IsNullOrWhiteSpace(config.PersonalAccessToken)))
        {
            var watcher = new RepoWatcherService(repoPath, config, inspector, apiClient, Console.Error);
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

        var mcpServer = new McpStdioServer(repoPath, config, inspector, apiClient);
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

    private static int UnknownCommand(string command)
    {
        Console.Error.WriteLine($"Unknown command '{command}'.");
        PrintHelp();
        return 1;
    }

    private static void PrintHelp()
    {
        Console.WriteLine("""
            MyScrumMaster (MSM) — AI Team Project Brain CLI

            Usage:
              msm login --server <url> --token <msm_pat_...>
              msm login --server <url> --email <email> [--name <name>] [--api-key <key>]
              msm whoami
              msm init [--repo <path>]
              msm setup [--ide antigravity|cursor|claude|codex|all] [--repo <path>]
              msm status [--repo <path>]
              msm watch [--repo <path>]
              msm mcp-serve [--repo <path>] [--no-watch]
            """);
    }
}
