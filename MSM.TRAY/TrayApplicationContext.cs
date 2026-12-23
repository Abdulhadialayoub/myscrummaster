using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Media;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Runtime.InteropServices;
using System.Text.Json;
using MSM.CLI.Config;
using MSM.COMMON.Dtos;
using MSM.COMMON.Enums;

namespace MSM.TRAY;

internal sealed class TrayApplicationContext : ApplicationContext
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly NotifyIcon _notifyIcon;
    private readonly ContextMenuStrip _contextMenu;
    private readonly ToolStripMenuItem _statusMenuItem;
    private readonly ToolStripMenuItem _watcherMenuItem;
    private readonly ToolStripMenuItem _soundMenuItem;
    private readonly System.Windows.Forms.Timer _pollTimer;
    private readonly HttpClient _httpClient = new() { Timeout = TimeSpan.FromSeconds(8) };
    private readonly CancellationTokenSource _shutdownCts = new();
    private readonly HashSet<string> _knownActiveDevelopers = new(StringComparer.OrdinalIgnoreCase);

    private Icon? _currentIcon;
    private IntPtr _currentIconHandle = IntPtr.Zero;
    private TrayHealthState? _currentState;
    private Process? _watcherProcess;
    private string? _watchedRepoName;
    private string _lastConflictSignature = string.Empty;
    private string _serverUrl = "http://localhost:5126";
    private bool _soundEnabled = true;
    private bool _hasCompletedInitialPoll;
    private bool _isPolling;
    private bool _isDisposed;

    private enum TrayHealthState
    {
        Connected,
        Conflict,
        Disconnected
    }

    public TrayApplicationContext()
    {
        _statusMenuItem = new ToolStripMenuItem("MyScrumMaster · Connecting...") { Enabled = false };
        var openDashboardItem = new ToolStripMenuItem("Open Dashboard", null, (_, _) => OpenDashboard());
        _watcherMenuItem = new ToolStripMenuItem("Start Watcher (Select Repo)...", null, (_, _) => ToggleWatcher());
        var refreshItem = new ToolStripMenuItem("Refresh Now", null, async (_, _) => await PollServerAsync());
        _soundMenuItem = new ToolStripMenuItem("Sound Alerts")
        {
            Checked = _soundEnabled,
            CheckOnClick = true
        };
        _soundMenuItem.CheckedChanged += (_, _) => _soundEnabled = _soundMenuItem.Checked;
        var exitItem = new ToolStripMenuItem("Exit", null, (_, _) => ExitApplication());

        _contextMenu = new ContextMenuStrip();
        _contextMenu.Items.Add(_statusMenuItem);
        _contextMenu.Items.Add(new ToolStripSeparator());
        _contextMenu.Items.Add(openDashboardItem);
        _contextMenu.Items.Add(_watcherMenuItem);
        _contextMenu.Items.Add(refreshItem);
        _contextMenu.Items.Add(_soundMenuItem);
        _contextMenu.Items.Add(new ToolStripSeparator());
        _contextMenu.Items.Add(exitItem);

        _notifyIcon = new NotifyIcon
        {
            Text = "MyScrumMaster Project Brain",
            ContextMenuStrip = _contextMenu,
            Visible = true
        };
        _notifyIcon.DoubleClick += (_, _) => OpenDashboard();

        UpdateTrayIcon(TrayHealthState.Disconnected);

        _pollTimer = new System.Windows.Forms.Timer { Interval = 15_000 };
        _pollTimer.Tick += async (_, _) => await PollServerAsync();
        _pollTimer.Start();

        _ = PollServerAsync();
    }

    private async Task PollServerAsync()
    {
        if (_isDisposed || _isPolling || _shutdownCts.IsCancellationRequested)
            return;

        _isPolling = true;
        try
        {
            var config = CliConfigStore.Load();
            if (!string.IsNullOrWhiteSpace(config.ServerUrl))
                _serverUrl = config.ServerUrl.Trim().TrimEnd('/');

            var pat = config.PersonalAccessToken?.Trim();
            var apiKey = config.ApiKey?.Trim();

            if (string.IsNullOrWhiteSpace(pat) && string.IsNullOrWhiteSpace(apiKey))
            {
                SetStatus(TrayHealthState.Disconnected, "Not signed in (run msm login)");
                return;
            }

            if (_watcherProcess is { HasExited: true })
                StopWatcher();

            using var request = new HttpRequestMessage(HttpMethod.Get, $"{_serverUrl}/api/brain/activity");
            if (!string.IsNullOrWhiteSpace(pat))
            {
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", pat);
            }
            else if (!string.IsNullOrWhiteSpace(apiKey))
            {
                request.Headers.Add("X-MSM-Api-Key", apiKey);
            }

            using var response = await _httpClient.SendAsync(request, _shutdownCts.Token);
            if (_isDisposed || _shutdownCts.IsCancellationRequested)
                return;

            if (!response.IsSuccessStatusCode)
            {
                SetStatus(TrayHealthState.Disconnected, $"Server response: HTTP {(int)response.StatusCode}");
                return;
            }

            var activity = await response.Content.ReadFromJsonAsync<TeamActivityResponseDto>(JsonOptions, _shutdownCts.Token);
            if (_isDisposed || _shutdownCts.IsCancellationRequested)
                return;

            var developers = activity?.ActiveDevelopers ?? [];

            var activeCount = developers.Count(d => d.Status == ActivityStatus.Active);
            var conflicts = DetectDirectConflicts(developers);
            var currentActiveKeys = developers
                .Where(d => d.Status == ActivityStatus.Active)
                .Select(d => $"{d.DeveloperEmail}|{d.RepositoryName}")
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            var hasNewActiveDeveloper = _hasCompletedInitialPoll
                && currentActiveKeys.Any(k => !_knownActiveDevelopers.Contains(k));

            _knownActiveDevelopers.Clear();
            foreach (var key in currentActiveKeys)
                _knownActiveDevelopers.Add(key);
            _hasCompletedInitialPoll = true;

            if (conflicts.Count > 0)
            {
                var conflictWord = conflicts.Count == 1 ? "conflict" : "conflicts";
                var summaryText = $"{conflicts.Count} file {conflictWord} ({conflicts[0]})";
                SetStatus(TrayHealthState.Conflict, summaryText);

                var signature = string.Join("|", conflicts.OrderBy(c => c));
                if (!string.Equals(signature, _lastConflictSignature, StringComparison.Ordinal))
                {
                    _lastConflictSignature = signature;
                    if (_soundEnabled)
                        SystemSounds.Exclamation.Play();
                    _notifyIcon.ShowBalloonTip(
                        5000,
                        "MyScrumMaster — Conflict Warning",
                        $"Concurrent edits detected: {string.Join(", ", conflicts.Take(3))}",
                        ToolTipIcon.Warning);
                }
            }
            else
            {
                _lastConflictSignature = string.Empty;
                if (hasNewActiveDeveloper && _soundEnabled)
                    SystemSounds.Asterisk.Play();
                var suffix = _watcherProcess is { HasExited: false } && !string.IsNullOrEmpty(_watchedRepoName)
                    ? $" · Watcher: {_watchedRepoName}"
                    : string.Empty;
                var devWord = activeCount == 1 ? "developer" : "developers";
                SetStatus(TrayHealthState.Connected, $"Connected · {activeCount} active {devWord}{suffix}");
            }
        }
        catch (OperationCanceledException)
        {
            // Expected on application shutdown
        }
        catch
        {
            if (!_isDisposed && !_shutdownCts.IsCancellationRequested)
                SetStatus(TrayHealthState.Disconnected, $"Cannot reach server ({_serverUrl})");
        }
        finally
        {
            _isPolling = false;
        }
    }

    private void SetStatus(TrayHealthState state, string statusText)
    {
        if (_isDisposed)
            return;

        UpdateTrayIcon(state);
        _statusMenuItem.Text = $"MSM · {statusText}";

        var tooltip = $"MyScrumMaster: {statusText}";
        _notifyIcon.Text = tooltip.Length <= 63 ? tooltip : tooltip[..63];
    }

    private void ToggleWatcher()
    {
        if (_watcherProcess is { HasExited: false })
        {
            StopWatcher();
            _ = PollServerAsync();
            return;
        }

        using var dialog = new FolderBrowserDialog
        {
            Description = "Select a Git repository folder to watch (read-only)",
            UseDescriptionForTitle = true,
            ShowNewFolderButton = false
        };

        if (dialog.ShowDialog() != DialogResult.OK || string.IsNullOrWhiteSpace(dialog.SelectedPath))
            return;

        var msmExe = ResolveCliExecutable();
        if (msmExe is null)
        {
            MessageBox.Show(
                "msm.exe was not found. Please install the CLI from the Dashboard or place msm.exe in the same folder as msm-tray.exe.",
                "MyScrumMaster",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
            return;
        }

        try
        {
            StopWatcher();
            var startInfo = new ProcessStartInfo
            {
                FileName = msmExe,
                UseShellExecute = false,
                CreateNoWindow = true,
                WorkingDirectory = dialog.SelectedPath
            };
            startInfo.ArgumentList.Add("watch");
            startInfo.ArgumentList.Add("--repo");
            startInfo.ArgumentList.Add(dialog.SelectedPath);

            _watcherProcess = Process.Start(startInfo);
            _watchedRepoName = Path.GetFileName(dialog.SelectedPath.TrimEnd(Path.DirectorySeparatorChar));
            if (string.IsNullOrWhiteSpace(_watchedRepoName))
                _watchedRepoName = dialog.SelectedPath;
            _watcherMenuItem.Text = $"Stop Watcher ({_watchedRepoName})";
            _notifyIcon.ShowBalloonTip(
                3500,
                "MyScrumMaster Watcher Started",
                $"Watching {_watchedRepoName} in read-only mode.",
                ToolTipIcon.Info);
            _ = PollServerAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Failed to start watcher: {ex.Message}", "MyScrumMaster", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void StopWatcher()
    {
        try
        {
            if (_watcherProcess is { HasExited: false })
                _watcherProcess.Kill(entireProcessTree: true);
        }
        catch
        {
            // Ignore process shutdown errors
        }
        finally
        {
            _watcherProcess?.Dispose();
            _watcherProcess = null;
            _watchedRepoName = null;
            _watcherMenuItem.Text = "Start Watcher (Select Repo)...";
        }
    }

    private void OpenDashboard()
    {
        if (!Uri.TryCreate(_serverUrl, UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo(uri.ToString()) { UseShellExecute = true });
        }
        catch
        {
            // Ignore browser launch errors
        }
    }

    private void ExitApplication()
    {
        _shutdownCts.Cancel();
        _pollTimer.Stop();
        StopWatcher();
        _notifyIcon.Visible = false;
        Application.Exit();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && !_isDisposed)
        {
            _isDisposed = true;
            _shutdownCts.Cancel();
            _pollTimer.Dispose();
            StopWatcher();
            _notifyIcon.Dispose();
            _contextMenu.Dispose();
            ReleaseCurrentIcon();
            _httpClient.Dispose();
            _shutdownCts.Dispose();
        }

        base.Dispose(disposing);
    }

    private void UpdateTrayIcon(TrayHealthState state)
    {
        if (_currentState == state)
            return;

        _currentState = state;
        var accent = state switch
        {
            TrayHealthState.Connected => Color.FromArgb(52, 211, 153),
            TrayHealthState.Conflict => Color.FromArgb(248, 113, 113),
            _ => Color.FromArgb(251, 191, 36)
        };

        using var bitmap = new Bitmap(16, 16);
        using (var g = Graphics.FromImage(bitmap))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.Transparent);

            using var bgBrush = new SolidBrush(Color.FromArgb(17, 17, 19));
            using var borderPen = new Pen(Color.FromArgb(82, 82, 91), 1.2f);
            g.FillEllipse(bgBrush, 1, 1, 14, 14);
            g.DrawEllipse(borderPen, 1, 1, 14, 14);

            using var dotBrush = new SolidBrush(accent);
            g.FillEllipse(dotBrush, 4.5f, 4.5f, 7f, 7f);
        }

        var nextHandle = bitmap.GetHicon();
        var nextIcon = Icon.FromHandle(nextHandle);
        _notifyIcon.Icon = nextIcon;

        ReleaseCurrentIcon();
        _currentIcon = nextIcon;
        _currentIconHandle = nextHandle;
    }

    private void ReleaseCurrentIcon()
    {
        if (_currentIcon is not null)
        {
            _currentIcon.Dispose();
            _currentIcon = null;
        }

        if (_currentIconHandle != IntPtr.Zero)
        {
            DestroyIcon(_currentIconHandle);
            _currentIconHandle = IntPtr.Zero;
        }
    }

    private static string? ResolveCliExecutable()
    {
        var localExe = Path.Combine(AppContext.BaseDirectory, "msm.exe");
        if (File.Exists(localExe))
            return localExe;

        var siblingExe = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "msm-cli", "msm.exe"));
        if (File.Exists(siblingExe))
            return siblingExe;

        var pathEnv = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
        foreach (var dir in pathEnv.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            var candidate = Path.Combine(dir.Trim(), "msm.exe");
            if (File.Exists(candidate))
                return candidate;
        }

        return null;
    }

    internal static List<string> DetectDirectConflicts(List<DeveloperActivitySummaryDto> developers)
    {
        var fileOwners = new Dictionary<string, (string Label, HashSet<string> Owners)>(StringComparer.OrdinalIgnoreCase);

        foreach (var dev in developers)
        {
            if (dev.Status == ActivityStatus.Stale)
                continue;

            var repo = dev.RepositoryName.Trim();
            var ownerEmail = dev.DeveloperEmail.Trim().ToLowerInvariant();
            if (string.IsNullOrEmpty(ownerEmail))
                continue;

            foreach (var file in dev.ModifiedFiles.Select(f => f.RelativePath).Concat(dev.PlannedFiles))
            {
                var normalized = file.Trim().Replace('\\', '/');
                while (normalized.StartsWith("./", StringComparison.Ordinal))
                    normalized = normalized[2..];
                normalized = normalized.TrimStart('/');
                if (string.IsNullOrEmpty(normalized))
                    continue;

                var key = $"{repo}|{normalized}";
                if (!fileOwners.TryGetValue(key, out var entry))
                {
                    var label = string.IsNullOrEmpty(repo) ? normalized : $"{repo}: {normalized}";
                    entry = (label, new HashSet<string>(StringComparer.OrdinalIgnoreCase));
                    fileOwners[key] = entry;
                }

                entry.Owners.Add(ownerEmail);
            }
        }

        return fileOwners.Values
            .Where(v => v.Owners.Count > 1)
            .Select(v => v.Label)
            .ToList();
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool DestroyIcon(IntPtr hIcon);
}
