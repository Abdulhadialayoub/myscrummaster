using System.Text;
using MSM.CLI.Concrete;
using MSM.CLI.Config;
using MSM.CLI.Git;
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

    private static async Task<List<string>> InitializeRepositoryAsync(RepoContext repo)
    {
        var changed = AgentRulesGenerator.InitializeRepository(repo.RepoRoot);
        var linkPath = Path.GetFullPath(Path.Combine(repo.RepoRoot, GitInspector.RepositoryLinkFile));
        if (!File.Exists(linkPath))
        {
            SafeFile.Write(linkPath, repo.RepositoryName + "\n");
            changed.Add(linkPath);
        }

        return changed;
    }

    private static void PrintRuleFiles(List<string> changed)
    {
        if (changed.Count == 0)
        {
            Console.WriteLine("Agent rule files are already up to date.");
            return;
        }

        Console.WriteLine("Created or updated agent rule files (commit these so the whole team gets them):");
        foreach (var file in changed)
            Console.WriteLine($"  + {file}");
    }

    private static async Task<int> HandleInitAsync(Dictionary<string, string?> options)
    {
        var repo = await new GitInspector().InspectIdentityAsync(options.GetValueOrDefault("repo") ?? Directory.GetCurrentDirectory());
        PrintRuleFiles(await InitializeRepositoryAsync(repo));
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

        var repo = await new GitInspector().InspectIdentityAsync(options.GetValueOrDefault("repo") ?? Directory.GetCurrentDirectory());
        var configs = (isAll ? McpConfigFile.SupportedIdes : [ide])
            .Select(name => McpConfigFile.Plan(name, repo.RepoRoot, exePath))
            .ToList();

        Console.WriteLine($"MSM setup for {repo.RepoRoot}");
        foreach (var config in configs)
        {
            var action = config.Problem is not null ? $"needs a manual edit: {config.Problem}"
                : !config.NeedsWrite ? "already set up"
                : config.OldContent is null ? "will be created"
                : "will get an 'msm' server (your other settings stay)";
            Console.WriteLine($"  {config.Ide,-12} {config.FullPath}: {action}");
        }
        Console.WriteLine("  rules        AGENTS.md, CLAUDE.md, .cursor/rules/msm.mdc, .agents/rules/msm.md: MSM section added or refreshed");
        Console.WriteLine("Existing files are backed up to ~/.msm/backups first.");

        if (!options.ContainsKey("yes"))
        {
            Console.Write("Apply these changes? [y/N] ");
            var answer = Console.ReadLine()?.Trim();
            if (!string.Equals(answer, "y", StringComparison.OrdinalIgnoreCase)
                && !string.Equals(answer, "yes", StringComparison.OrdinalIgnoreCase))
            {
                Console.WriteLine();
                Console.WriteLine("Nothing was changed. Use --yes to apply without this question.");
                return 1;
            }
        }

        PrintRuleFiles(await InitializeRepositoryAsync(repo));

        var written = configs.Where(c => c.NeedsWrite).ToList();
        foreach (var config in written)
        {
            SafeFile.Write(config.FullPath, config.NewContent!);
            Console.WriteLine($"  + {config.FullPath}");
        }

        ExcludeFromGit(repo.RepoRoot, written.Where(c => c.OldContent is null).Select(c => c.FullPath));
        if (written.Any(c => c.OldContent is not null))
            Console.WriteLine("Note: the 'msm' entry holds paths from this computer. Do not commit it in files your team shares.");

        foreach (var config in configs.Where(c => c.Problem is not null))
        {
            Console.WriteLine();
            Console.WriteLine($"Add this to {config.FullPath} yourself:");
            Console.WriteLine(McpConfigFile.BuildContent(config.Ide, null, repo.RepoRoot, exePath));
        }

        Console.WriteLine();
        Console.WriteLine("Done. Restart your AI tool and approve the 'msm' server if it asks. Codex loads project settings only in trusted projects.");
        return 0;
    }

    // The new config files hold paths from this computer, so hide them locally without touching the shared .gitignore.
    private static void ExcludeFromGit(string repoRoot, IEnumerable<string> newFiles)
    {
        var entries = newFiles.Select(f => "/" + Path.GetRelativePath(repoRoot, f).Replace('\\', '/')).ToList();
        if (entries.Count == 0)
            return;

        if (!Directory.Exists(Path.Combine(repoRoot, ".git")))
        {
            Console.WriteLine($"Note: do not commit {string.Join(", ", entries)}; they hold paths from this computer.");
            return;
        }

        var infoDir = Directory.CreateDirectory(Path.Combine(repoRoot, ".git", "info")).FullName;
        var excludePath = Path.Combine(infoDir, "exclude");
        var existing = File.Exists(excludePath) ? File.ReadAllLines(excludePath) : [];
        File.AppendAllLines(excludePath, entries.Except(existing).Prepend(string.Empty));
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
              msm setup [--ide antigravity|cursor|claude|codex|opencode|all] [--repo <path>] [--yes]
              msm status [--repo <path>]
              msm watch [--repo <path>]
              msm mcp-serve [--repo <path>] [--no-watch]
            """);
    }
}
