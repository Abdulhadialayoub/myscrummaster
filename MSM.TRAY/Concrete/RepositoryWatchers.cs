using System.Collections.Concurrent;
using System.Text;
using MSM.CLI.Abstract;
using MSM.CLI.Concrete;
using MSM.CLI.Config;
using MSM.CLI.Watcher;

namespace MSM.TRAY.Concrete;

/// <summary>Runs one read-only watcher per remembered repository inside the tray process.</summary>
internal sealed class RepositoryWatchers(CliConfig config, IBrainApiClient apiClient) : IDisposable
{
    private readonly ConcurrentDictionary<string, Watcher> _watchers = new(StringComparer.OrdinalIgnoreCase);

    private sealed record Watcher(CancellationTokenSource Stop, Task Run, WarningLog Log);

    /// <summary>Starts missing watchers, restarts failed ones and stops removed ones.</summary>
    public void Update(IReadOnlyCollection<string> paths)
    {
        foreach (var path in _watchers.Keys.Except(paths, StringComparer.OrdinalIgnoreCase))
            Stop(path);

        foreach (var path in paths)
        {
            if (_watchers.TryGetValue(path, out var existing))
            {
                if (!existing.Run.IsCompleted)
                    continue;
                Stop(path);
            }

            if (!Directory.Exists(path))
                continue;

            var stop = new CancellationTokenSource();
            var log = new WarningLog();
            var service = new RepoWatcherService(path, config, new GitInspector(), apiClient, log);
            _watchers[path] = new Watcher(stop, Task.Run(() => service.RunAsync(stop.Token)), log);
        }
    }

    public string? GetProblem(string path)
    {
        if (!Directory.Exists(path))
            return "folder not found";
        if (!_watchers.TryGetValue(path, out var watcher) || watcher.Run.IsCompleted)
            return "not running";
        return watcher.Log.HasRecentWarning ? "server did not accept the last update" : null;
    }

    public void Dispose()
    {
        foreach (var path in _watchers.Keys)
            Stop(path);
    }

    private void Stop(string path)
    {
        if (!_watchers.TryRemove(path, out var watcher))
            return;

        watcher.Stop.Cancel();
        // Reading Exception marks a failed watcher as handled.
        _ = watcher.Run.ContinueWith(t => { _ = t.Exception; watcher.Stop.Dispose(); }, TaskScheduler.Default);
    }

    private sealed class WarningLog : TextWriter
    {
        private long _lastWarning = long.MinValue;

        public override Encoding Encoding => Encoding.UTF8;

        // Watchers report at least every 30 seconds, so an older warning means later updates succeeded.
        public bool HasRecentWarning
        {
            get
            {
                var last = Interlocked.Read(ref _lastWarning);
                return last != long.MinValue && Environment.TickCount64 - last < 40_000;
            }
        }

        public override Task WriteLineAsync(string? value)
        {
            if (value?.Contains("warning", StringComparison.OrdinalIgnoreCase) == true)
                Interlocked.Exchange(ref _lastWarning, Environment.TickCount64);
            return Task.CompletedTask;
        }
    }
}
