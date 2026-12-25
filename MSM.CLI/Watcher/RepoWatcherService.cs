using System.Net;
using MSM.CLI.Abstract;
using MSM.CLI.Config;
using MSM.CLI.Git;
using MSM.COMMON.Dtos;
using MSM.COMMON.Enums;

namespace MSM.CLI.Watcher;

public sealed class RepoWatcherService(
    string repoPath,
    CliConfig config,
    IGitInspector gitInspector,
    IMsmApiClient apiClient,
    TextWriter? logWriter = null,
    TimeProvider? timeProvider = null,
    Func<AgentWorkDto>? getAgent = null)
{
    private const int MaxHeartbeatFiles = 500;
    private static readonly string[] IgnoredSegments =
    [
        "/.git/", "/bin/", "/obj/", "/node_modules/", "/.vs/", "/.idea/", "/.msm/",
        "/dist/", "/build/", "/.next/", "/testresults/", "/packages/"
    ];

    private readonly TextWriter _log = logWriter ?? Console.Error;
    private readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;
    private readonly SemaphoreSlim _syncLock = new(1, 1);
    private string _lastFilesSignature = string.Empty;
    private volatile bool _signedOut;

    public async Task RunAsync(CancellationToken cancellationToken = default)
    {
        var initialContext = await gitInspector.InspectAsync(repoPath, cancellationToken);
        var repoRoot = initialContext.RepoRoot;

        await _log.WriteLineAsync($"[msm-watch] Watching '{initialContext.RepositoryName}' ({repoRoot}) on branch '{initialContext.Branch}'...");
        await SyncOnceAsync(repoRoot, cancellationToken);

        var signalDisposed = 0;
        using var changeSignal = new SemaphoreSlim(0, 1);
        using var fileWatcher = CreateWatcher(repoRoot, includeSubdirectories: true, "*", changeSignal, () => Volatile.Read(ref signalDisposed) != 0);
        using var headWatcher = TryCreateHeadWatcher(repoRoot, changeSignal, () => Volatile.Read(ref signalDisposed) != 0);

        var debounceWindow = TimeSpan.FromSeconds(3);
        var keepAliveInterval = TimeSpan.FromSeconds(30);

        try
        {
            while (!cancellationToken.IsCancellationRequested && !_signedOut)
            {
                var triggered = await changeSignal.WaitAsync(keepAliveInterval, cancellationToken);
                if (triggered)
                {
                    await Task.Delay(debounceWindow, cancellationToken);
                    while (changeSignal.CurrentCount > 0)
                        changeSignal.Wait(0);
                }

                await SyncOnceAsync(repoRoot, cancellationToken);
            }
        }
        finally
        {
            Interlocked.Exchange(ref signalDisposed, 1);
            fileWatcher.EnableRaisingEvents = false;
            if (headWatcher is not null)
                headWatcher.EnableRaisingEvents = false;
        }
    }

    public async Task SyncOnceAsync(string targetPath, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(config.DeveloperEmail)
            && string.IsNullOrWhiteSpace(config.PersonalAccessToken)
            && string.IsNullOrWhiteSpace(config.ApiKey))
        {
            return;
        }

        await _syncLock.WaitAsync(cancellationToken);
        try
        {
            var context = await gitInspector.InspectAsync(targetPath, cancellationToken);
            var email = string.IsNullOrWhiteSpace(config.DeveloperEmail) ? "token@msm.local" : config.DeveloperEmail;
            var cappedFiles = context.ModifiedFiles.Count <= MaxHeartbeatFiles
                ? context.ModifiedFiles
                : context.ModifiedFiles
                    .OrderByDescending(f => f.IsStaged)
                    .ThenBy(f => string.Equals(f.ChangeType, "untracked", StringComparison.OrdinalIgnoreCase) ? 1 : 0)
                    .Take(MaxHeartbeatFiles)
                    .ToList();

            var heartbeat = new DeveloperHeartbeatDto(
                email,
                config.DeveloperName,
                context.RepositoryName,
                context.Branch,
                cappedFiles,
                _timeProvider.GetUtcNow().UtcDateTime,
                getAgent?.Invoke());

            await apiClient.SendHeartbeatAsync(heartbeat, cancellationToken);

            var currentSignature = string.Join('|', cappedFiles.Select(f => f.RelativePath).OrderBy(p => p));
            if (cappedFiles.Count > 0 && !string.Equals(currentSignature, _lastFilesSignature, StringComparison.Ordinal))
            {
                _lastFilesSignature = currentSignature;
                await WarnOnDirectConflictsAsync(email, context with { ModifiedFiles = cappedFiles }, cancellationToken);
            }
            else if (cappedFiles.Count == 0)
            {
                _lastFilesSignature = string.Empty;
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.Unauthorized)
        {
            // The token was removed or expired, so there is no reason to keep reading the repository.
            _signedOut = true;
            await _log.WriteLineAsync("[msm-watch] Stopped: you are signed out. Sign in again, then restart msm or your AI tool.");
        }
        catch (Exception ex)
        {
            await _log.WriteLineAsync($"[msm-watch] Heartbeat sync warning: {ex.Message}");
        }
        finally
        {
            _syncLock.Release();
        }
    }

    private async Task WarnOnDirectConflictsAsync(
        string email,
        RepoContext context,
        CancellationToken cancellationToken)
    {
        var plannedFiles = context.ModifiedFiles.Select(f => f.RelativePath).Take(100).ToList();
        var overlap = await apiClient.CheckOverlapAsync(
            new OverlapCheckRequestDto(
                email,
                context.RepositoryName,
                context.Branch,
                $"Local edits on {context.Branch}",
                plannedFiles),
            cancellationToken);

        var directConflicts = overlap.Matches
            .Where(m => m.Severity == OverlapStatus.DirectConflict)
            .ToList();

        if (directConflicts.Count > 0)
        {
            var first = directConflicts[0];
            await _log.WriteLineAsync(
                $"[msm-conflict] ALERT: {first.DeveloperName ?? first.DeveloperEmail} on '{first.Branch}' is also editing: {string.Join(", ", first.MatchedFiles)}");
        }
    }

    private static FileSystemWatcher CreateWatcher(
        string path,
        bool includeSubdirectories,
        string filter,
        SemaphoreSlim signal,
        Func<bool> isDisposed)
    {
        var watcher = new FileSystemWatcher(path, filter)
        {
            IncludeSubdirectories = includeSubdirectories,
            InternalBufferSize = 65536,
            NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.CreationTime,
            EnableRaisingEvents = true
        };

        void OnChanged(object _, FileSystemEventArgs e)
        {
            if (ShouldIgnore(e.FullPath))
                return;

            TryPulseSignal(signal, isDisposed);
        }

        watcher.Changed += OnChanged;
        watcher.Created += OnChanged;
        watcher.Deleted += OnChanged;
        watcher.Renamed += (s, e) => OnChanged(s, e);
        watcher.Error += (_, _) => TryPulseSignal(signal, isDisposed);
        return watcher;
    }

    private static FileSystemWatcher? TryCreateHeadWatcher(
        string repoRoot,
        SemaphoreSlim signal,
        Func<bool> isDisposed)
    {
        var gitDir = Path.Combine(repoRoot, ".git");
        if (!Directory.Exists(gitDir))
            return null;

        var watcher = new FileSystemWatcher(gitDir, "HEAD")
        {
            IncludeSubdirectories = false,
            NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName,
            EnableRaisingEvents = true
        };

        void OnHeadChanged(object _, FileSystemEventArgs __)
            => TryPulseSignal(signal, isDisposed);

        watcher.Changed += OnHeadChanged;
        watcher.Created += OnHeadChanged;
        watcher.Renamed += (s, e) => OnHeadChanged(s, e);
        return watcher;
    }

    private static void TryPulseSignal(SemaphoreSlim signal, Func<bool> isDisposed)
    {
        if (isDisposed())
            return;

        try
        {
            if (signal.CurrentCount == 0)
                signal.Release();
        }
        catch (SemaphoreFullException)
        {
        }
        catch (ObjectDisposedException)
        {
        }
    }

    private static bool ShouldIgnore(string fullPath)
    {
        var normalized = "/" + fullPath.Replace('\\', '/').Trim('/') + "/";
        return IgnoredSegments.Any(seg => normalized.Contains(seg, StringComparison.OrdinalIgnoreCase));
    }
}
