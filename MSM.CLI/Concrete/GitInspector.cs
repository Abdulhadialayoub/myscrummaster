using System.Diagnostics;
using System.Text;
using MSM.CLI.Abstract;
using MSM.CLI.Git;
using MSM.COMMON.Dtos;

namespace MSM.CLI.Concrete;

public class GitInspector(TimeProvider? timeProvider = null) : IGitInspector
{
    private static readonly TimeSpan GitCommandTimeout = TimeSpan.FromSeconds(15);
    public const string RepositoryLinkFile = ".msm/repository";
    private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;

    public async Task<RepoContext> InspectAsync(string repoPath, CancellationToken cancellationToken = default)
    {
        var fullPath = Path.GetFullPath(string.IsNullOrWhiteSpace(repoPath) ? Directory.GetCurrentDirectory() : repoPath);
        var rootResult = await RunGitAsync(fullPath, "rev-parse --show-toplevel", cancellationToken);
        var repoRoot = rootResult.ExitCode == 0 && !string.IsNullOrWhiteSpace(rootResult.Output)
            ? rootResult.Output.Trim()
            : fullPath;

        var repoName = await ResolveRepositoryNameAsync(repoRoot, cancellationToken);
        var statusResult = await RunGitAsync(repoRoot, "-c core.quotepath=false status --porcelain=v2 --branch", cancellationToken);

        var snapshot = statusResult.ExitCode == 0
            ? GitStatusParser.Parse(statusResult.Output, _timeProvider.GetUtcNow().UtcDateTime)
            : new GitStatusSnapshot(ReadHeadBranchFallback(repoRoot), []);

        var enrichedFiles = snapshot.ModifiedFiles;
        if (enrichedFiles.Any(f => !string.Equals(f.ChangeType, "untracked", StringComparison.OrdinalIgnoreCase)))
            enrichedFiles = await EnrichWithDiffMetadataAsync(repoRoot, enrichedFiles, cancellationToken);

        return new RepoContext(repoRoot, repoName, snapshot.Branch, enrichedFiles);
    }

    public async Task<RepoContext> InspectIdentityAsync(string repoPath, CancellationToken cancellationToken = default)
    {
        var fullPath = Path.GetFullPath(string.IsNullOrWhiteSpace(repoPath) ? Directory.GetCurrentDirectory() : repoPath);
        var rootResult = await RunGitAsync(fullPath, "rev-parse --show-toplevel", cancellationToken);
        var repoRoot = rootResult.ExitCode == 0 && !string.IsNullOrWhiteSpace(rootResult.Output)
            ? rootResult.Output.Trim()
            : fullPath;

        var repoNameTask = ResolveRepositoryNameAsync(repoRoot, cancellationToken);
        var branchTask = RunGitAsync(repoRoot, "rev-parse --abbrev-ref HEAD", cancellationToken);
        await Task.WhenAll(repoNameTask, branchTask);

        var repoName = await repoNameTask;
        var branchResult = await branchTask;
        var branch = branchResult.ExitCode == 0 && !string.IsNullOrWhiteSpace(branchResult.Output)
            ? branchResult.Output.Trim()
            : ReadHeadBranchFallback(repoRoot);

        return new RepoContext(repoRoot, repoName, branch, []);
    }

    private static async Task<List<ActiveFileDto>> EnrichWithDiffMetadataAsync(
        string repoRoot,
        List<ActiveFileDto> files,
        CancellationToken cancellationToken)
    {
        var unstagedNumstatTask = RunGitAsync(repoRoot, "-c core.quotepath=false diff --numstat", cancellationToken);
        var stagedNumstatTask = RunGitAsync(repoRoot, "-c core.quotepath=false diff --cached --numstat", cancellationToken);
        var unstagedDiffTask = RunGitAsync(repoRoot, "-c core.quotepath=false diff -U0", cancellationToken);
        var stagedDiffTask = RunGitAsync(repoRoot, "-c core.quotepath=false diff --cached -U0", cancellationToken);

        await Task.WhenAll(unstagedNumstatTask, stagedNumstatTask, unstagedDiffTask, stagedDiffTask);

        var unstagedNumstat = await unstagedNumstatTask;
        var stagedNumstat = await stagedNumstatTask;
        var unstagedDiff = await unstagedDiffTask;
        var stagedDiff = await stagedDiffTask;

        var stats = new Dictionary<string, FileDiffStats>(StringComparer.OrdinalIgnoreCase);
        MergeStats(stats, GitDiffMetadataParser.ParseNumstat(unstagedNumstat.Output));
        MergeStats(stats, GitDiffMetadataParser.ParseNumstat(stagedNumstat.Output));

        var symbols = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        MergeSymbols(symbols, GitDiffMetadataParser.ParseTouchedSymbols(unstagedDiff.Output));
        MergeSymbols(symbols, GitDiffMetadataParser.ParseTouchedSymbols(stagedDiff.Output));

        return files.Select(f =>
        {
            var normalized = f.RelativePath.Replace('\\', '/');
            stats.TryGetValue(normalized, out var fileStats);
            symbols.TryGetValue(normalized, out var fileSymbols);

            return f with
            {
                LinesAdded = fileStats?.LinesAdded,
                LinesDeleted = fileStats?.LinesDeleted,
                ChangedSymbols = fileSymbols
            };
        }).ToList();
    }

    private static void MergeStats(
        Dictionary<string, FileDiffStats> target,
        Dictionary<string, FileDiffStats> source)
    {
        foreach (var (path, stat) in source)
        {
            if (target.TryGetValue(path, out var existing))
                target[path] = new FileDiffStats(existing.LinesAdded + stat.LinesAdded, existing.LinesDeleted + stat.LinesDeleted);
            else
                target[path] = stat;
        }
    }

    private static void MergeSymbols(
        Dictionary<string, List<string>> target,
        Dictionary<string, List<string>> source)
    {
        foreach (var (path, syms) in source)
        {
            if (!target.TryGetValue(path, out var existing))
            {
                target[path] = [.. syms];
                continue;
            }

            foreach (var sym in syms)
            {
                if (!existing.Contains(sym, StringComparer.OrdinalIgnoreCase))
                    existing.Add(sym);
            }
        }
    }

    public static string ReadHeadBranchFallback(string repoRoot)
    {
        try
        {
            var headPath = Path.Combine(repoRoot, ".git", "HEAD");
            if (!File.Exists(headPath))
                return "HEAD";

            var content = File.ReadAllText(headPath).Trim();
            const string refPrefix = "ref: refs/heads/";
            return content.StartsWith(refPrefix, StringComparison.OrdinalIgnoreCase)
                ? content[refPrefix.Length..]
                : content;
        }
        catch
        {
            return "HEAD";
        }
    }

    private static async Task<string> ResolveRepositoryNameAsync(string repoRoot, CancellationToken cancellationToken)
    {
        // The committed link file keeps a project attached to its MSM data when the Git remote is renamed or moved.
        var linkPath = Path.Combine(repoRoot, RepositoryLinkFile);
        if (File.Exists(linkPath))
        {
            var linkedName = (await File.ReadAllTextAsync(linkPath, cancellationToken)).Trim();
            if (linkedName.Length > 0)
                return linkedName;
        }

        var remoteResult = await RunGitAsync(repoRoot, "remote get-url origin", cancellationToken);
        if (remoteResult.ExitCode == 0 && !string.IsNullOrWhiteSpace(remoteResult.Output))
        {
            var rawUrl = remoteResult.Output.Trim().TrimEnd('/');
            var lastSlash = rawUrl.LastIndexOfAny(['/', ':']);
            var candidate = lastSlash >= 0 ? rawUrl[(lastSlash + 1)..] : rawUrl;
            if (candidate.EndsWith(".git", StringComparison.OrdinalIgnoreCase))
                candidate = candidate[..^4];

            if (!string.IsNullOrWhiteSpace(candidate))
                return candidate;
        }

        return new DirectoryInfo(repoRoot).Name;
    }

    private static async Task<(int ExitCode, string Output)> RunGitAsync(
        string workingDirectory,
        string arguments,
        CancellationToken cancellationToken)
    {
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(GitCommandTimeout);

        Process? process = null;
        try
        {
            process = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = "git",
                    Arguments = arguments,
                    WorkingDirectory = workingDirectory,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    StandardOutputEncoding = Encoding.UTF8,
                    StandardErrorEncoding = Encoding.UTF8,
                    UseShellExecute = false,
                    CreateNoWindow = true
                }
            };

            process.Start();
            var outputTask = process.StandardOutput.ReadToEndAsync(timeoutCts.Token);
            var errorTask = process.StandardError.ReadToEndAsync(timeoutCts.Token);
            await process.WaitForExitAsync(timeoutCts.Token);
            var output = await outputTask;
            _ = await errorTask;

            return (process.ExitCode, output);
        }
        catch (OperationCanceledException)
        {
            TryKillProcess(process);
            if (cancellationToken.IsCancellationRequested)
                throw;

            return (-1, string.Empty);
        }
        catch
        {
            TryKillProcess(process);
            return (-1, string.Empty);
        }
        finally
        {
            process?.Dispose();
        }
    }

    private static void TryKillProcess(Process? process)
    {
        try
        {
            if (process is { HasExited: false })
                process.Kill(entireProcessTree: true);
        }
        catch
        {
            // Ignore cleanup errors when process already exited
        }
    }
}
