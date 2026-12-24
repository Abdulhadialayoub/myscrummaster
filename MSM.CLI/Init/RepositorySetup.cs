using System.Net;
using System.Text;
using MSM.CLI.Abstract;
using MSM.CLI.Concrete;
using MSM.CLI.Config;
using MSM.CLI.Git;
using MSM.COMMON.Dtos;

namespace MSM.CLI.Init;

/// <summary>Connects AI tools to MSM in one repository. Shared by 'msm setup' and the tray app.</summary>
public sealed record RepositorySetup(RepoContext Repo, IReadOnlyList<McpConfigFile> Configs, string ExecutablePath)
{
    public static async Task<RepositorySetup> PlanAsync(
        string repoPath,
        IEnumerable<string> ides,
        string executablePath,
        CancellationToken cancellationToken = default)
    {
        var repo = await new GitInspector().InspectIdentityAsync(repoPath, cancellationToken);
        return new RepositorySetup(repo, [.. ides.Select(ide => McpConfigFile.Plan(ide, repo.RepoRoot, executablePath))], executablePath);
    }

    public static bool IsRepository(ProjectSummaryDto project, string repositoryName)
        => string.Equals(project.RepositoryName, repositoryName, StringComparison.OrdinalIgnoreCase);

    public static async Task<bool> HasProjectAsync(IMsmApiClient api, string repositoryName, CancellationToken cancellationToken = default)
        => (await api.GetProjectsAsync(cancellationToken)).Exists(p => IsRepository(p, repositoryName));

    /// <summary>Creates the MSM project. The repository can be local only: MSM needs just its name.</summary>
    public static async Task<(bool Created, string Message)> CreateProjectAsync(
        IMsmApiClient api,
        string repositoryName,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var project = await api.CreateProjectAsync(new CreateProjectRequestDto(repositoryName, repositoryName, null), cancellationToken);
            return (true, $"Created project '{project.Name}'. Teammates join with the invite code {project.InviteCode}.");
        }
        catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.Conflict)
        {
            return (false, $"The name '{repositoryName}' already belongs to a project you are not in. If it is your team's project, ask its owner for "
                + $"an invite code. If yours is a different project, write another name in {GitInspector.RepositoryLinkFile} and run 'msm setup' again.");
        }
        catch (HttpRequestException ex)
        {
            return (false, $"The project could not be created: {ex.Message}");
        }
    }

    public string Describe()
    {
        var text = new StringBuilder().AppendLine($"MSM setup for {Repo.RepoRoot}");
        foreach (var config in Configs)
        {
            var action = config.Problem is not null ? $"needs a manual edit: {config.Problem}"
                : !config.NeedsWrite ? "already set up"
                : config.OldContent is null ? "will be created"
                : "will get an 'msm' server (your other settings stay)";
            text.AppendLine($"  {config.Ide,-12} {config.FullPath}: {action}");
        }

        text.AppendLine("  rules        AGENTS.md, CLAUDE.md, .cursor/rules/msm.mdc, .agents/rules/msm.md: MSM section added or refreshed");
        return text.Append("Existing files are backed up to ~/.msm/backups first.").ToString();
    }

    public void Apply(TextWriter output)
    {
        WriteRules(Repo, output);

        var written = Configs.Where(c => c.NeedsWrite).ToList();
        foreach (var config in written)
        {
            SafeFile.Write(config.FullPath, config.NewContent!);
            output.WriteLine($"  + {config.FullPath}");
        }

        ExcludeFromGit(Repo.RepoRoot, written.Where(c => c.OldContent is null).Select(c => c.FullPath), output);
        if (written.Any(c => c.OldContent is not null))
            output.WriteLine("Note: the 'msm' entry holds paths from this computer. Do not commit it in files your team shares.");

        foreach (var config in Configs.Where(c => c.Problem is not null))
        {
            output.WriteLine();
            output.WriteLine($"Add this to {config.FullPath} yourself:");
            output.WriteLine(McpConfigFile.BuildContent(config.Ide, null, Repo.RepoRoot, ExecutablePath));
        }

        output.WriteLine();
        output.WriteLine("Done. Restart your AI tool and approve the 'msm' server if it asks. Codex loads project settings only in trusted projects.");
    }

    public static void WriteRules(RepoContext repo, TextWriter output)
    {
        var changed = AgentRulesGenerator.InitializeRepository(repo.RepoRoot);
        var linkPath = Path.GetFullPath(Path.Combine(repo.RepoRoot, GitInspector.RepositoryLinkFile));
        if (!File.Exists(linkPath))
        {
            SafeFile.Write(linkPath, repo.RepositoryName + "\n");
            changed.Add(linkPath);
        }

        if (changed.Count == 0)
        {
            output.WriteLine("Agent rule files are already up to date.");
            return;
        }

        output.WriteLine("Created or updated agent rule files (commit these so the whole team gets them):");
        foreach (var file in changed)
            output.WriteLine($"  + {file}");
    }

    // The new config files hold paths from this computer, so hide them locally without touching the shared .gitignore.
    private static void ExcludeFromGit(string repoRoot, IEnumerable<string> newFiles, TextWriter output)
    {
        var entries = newFiles.Select(f => "/" + Path.GetRelativePath(repoRoot, f).Replace('\\', '/')).ToList();
        if (entries.Count == 0)
            return;

        if (!Directory.Exists(Path.Combine(repoRoot, ".git")))
        {
            output.WriteLine($"Note: do not commit {string.Join(", ", entries)}; they hold paths from this computer.");
            return;
        }

        var infoDir = Directory.CreateDirectory(Path.Combine(repoRoot, ".git", "info")).FullName;
        var excludePath = Path.Combine(infoDir, "exclude");
        var existing = File.Exists(excludePath) ? File.ReadAllLines(excludePath) : [];
        File.AppendAllLines(excludePath, entries.Except(existing).Prepend(string.Empty));
    }
}
