using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Media;
using System.Net;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using MSM.CLI.Concrete;
using MSM.CLI.Config;
using MSM.CLI.Init;
using MSM.CLI.Watcher;
using MSM.COMMON.Dtos;
using MSM.COMMON.Enums;
using MSM.TRAY.Concrete;

namespace MSM.TRAY;

internal sealed class TrayApplicationContext : ApplicationContext
{
    private const int MaxMenuItems = 15;
    private static readonly TimeSpan LiveInterval = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan UpdateRetryInterval = TimeSpan.FromHours(1);
    /// <summary>One failed request is often only a computer that just woke up.</summary>
    private const int FailuresUntilOffline = 2;
    private static readonly TimeSpan SummaryInterval = TimeSpan.FromMinutes(10);
    // Joins changes that come together, and leaves the previous notification on screen long enough to click it.
    private static readonly TimeSpan NewsInterval = TimeSpan.FromSeconds(5);

    private readonly NotifyIcon _notifyIcon;
    private readonly ContextMenuStrip _contextMenu = new();
    private readonly ToolStripLabel _statusItem = new("MyScrumMaster\nConnecting...") { ForeColor = Theme.Text, ImageScaling = ToolStripItemImageScaling.None, ImageAlign = ContentAlignment.MiddleLeft, TextAlign = ContentAlignment.MiddleLeft, Margin = new Padding(2, 6, 2, 6) };
    private readonly ToolStripMenuItem _tasksItem = new("My Tasks");
    private readonly ToolStripMenuItem _conflictsItem = new("Conflicts");
    private readonly ToolStripMenuItem _repositoriesItem = new("Repositories");
    private readonly ToolStripMenuItem _serversItem = new("Servers");
    private readonly ToolStripMenuItem _signInItem = new("Sign In...");
    private readonly ToolStripMenuItem _updatesItem = new("Updates");
    private readonly ToolStripMenuItem _updateItem = new("Check Now");
    private readonly (int Days, ToolStripMenuItem Item)[] _updateSchedule =
    [
        (1, new("Check Every Day")),
        (7, new("Check Every Week")),
        (30, new("Check Every Month")),
        (0, new("Stay on This Version..."))
    ];
    private readonly ToolStripMenuItem _signOutItem = new("Sign Out...");
    private readonly ToolStripMenuItem _chatItem = new("Team Chat");
    private readonly ToolStripMenuItem _refreshItem = new("Refresh Now");
    private readonly ToolStripMenuItem _notificationsItem = new("Notifications");
    private readonly ToolStripMenuItem _soundItem = new("Sound Alerts") { Checked = true, CheckOnClick = true };
    private readonly ToolStripMenuItem _messageTextItem = new("Show Message Text");
    private readonly (bool Show, bool AtOnce, ToolStripMenuItem Item)[] _newsSchedule =
    [
        (true, true, new("Team News at Once")),
        (true, false, new("Team News Every 10 Minutes")),
        (false, false, new("No Team News"))
    ];
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = (int)PollInterval.TotalMilliseconds };
    private readonly System.Windows.Forms.Timer _summaryTimer = new() { Interval = (int)NewsInterval.TotalMilliseconds };
    private readonly SynchronizationContext _uiContext;
    private readonly CancellationTokenSource _shutdown = new();
    private readonly HashSet<string> _knownConflicts = [];
    // shortcut: counts only messages that arrive while the app runs, until the server remembers what each person read.
    private readonly Dictionary<(Guid ProjectId, Guid? PlanItemId), int> _unread = [];

    private Icon? _currentIcon;
    private IntPtr _currentIconHandle = IntPtr.Zero;
    private TrayHealthState? _currentState;
    private CliConfig _config = new();
    private Session? _session;
    private ChatForm? _chat;
    private SetupGuideForm? _setupGuide;
    private StartForm? _start;
    private UpdateForm? _update;
    private int _failures;
    private bool _toolsConnected;
    private List<PlanItemDto> _myTasks = [];
    private List<FileConflict> _conflicts = [];
    /// <summary>Null while the server cannot be reached.</summary>
    private List<DeveloperActivitySummaryDto>? _team;
    private bool _planChanged = true;
    private string? _rejectedSessionKey;
    private Action? _notificationClick;
    private bool _isRefreshing;
    private bool _refreshAgain;
    private bool _liveRefreshQueued;
    private bool _dialogOpen;
    private bool _isDisposed;
    private bool _isUpdating;

    /// <summary>The program to start after this one ends: the installed or updated app.</summary>
    public string? RestartPath { get; private set; }

    private enum TrayHealthState
    {
        Connected,
        Conflict,
        Disconnected
    }

    /// <summary>Everything tied to one signed-in account, replaced as a whole when the account changes.</summary>
    private sealed record Session(string Key, HttpClient Http, MsmApiClient Api, LiveUpdatesClient Live, RepositoryWatchers Watchers, TeamDigest Digest)
    {
        /// <summary>Display names by repository.</summary>
        public Dictionary<string, string> Projects { get; set; } = [];
        public DateTime? TokenExpiresAtUtc { get; set; }
        public DateTime NextUpdateCheckUtc { get; set; }
        public int LastExpiryWarningDays { get; set; } = int.MaxValue;

        public void Close()
        {
            Watchers.Dispose();
            _ = Live.DisposeAsync().AsTask();
            Http.Dispose();
        }
    }

    /// <param name="updated">This is the first start after an update.</param>
    public TrayApplicationContext(bool updated)
    {
        _signInItem.Click += (_, _) => SignIn();
        _signOutItem.Click += async (_, _) => await SignOutAsync();
        _updateItem.Click += async (_, _) => await UpdateAppAsync(ask: true);
        _updatesItem.DropDownItems.AddRange([_updateItem, new ToolStripSeparator(), .. _updateSchedule.Select(s => s.Item)]);
        foreach (var (days, item) in _updateSchedule)
            item.Click += (_, _) => SetUpdateSchedule(days);
        foreach (var (show, atOnce, item) in _newsSchedule)
            item.Click += (_, _) => UpdateConfig(config => (config.TeamSummary, config.TeamNewsAtOnce) = (show, atOnce));
        _messageTextItem.Click += (_, _) => UpdateConfig(config => config.ShowMessageText = !config.ShowMessageText);
        _chatItem.Click += (_, _) => OpenChat();
        _refreshItem.Click += (_, _) => RefreshAll();
        _notificationsItem.DropDownItems.AddRange([_soundItem, _messageTextItem, new ToolStripSeparator(), .. _newsSchedule.Select(s => s.Item)]);
        var help = new ToolStripMenuItem("Help");
        help.DropDownItems.AddRange(
        [
            new ToolStripMenuItem("Setup Guide", null, (_, _) => OpenSetupGuide()),
            new ToolStripMenuItem("Documentation", null, (_, _) => OpenPage("docs")),
            new ToolStripMenuItem("Help && FAQ", null, (_, _) => OpenPage("help")),
            new ToolStripSeparator(),
            new ToolStripMenuItem("About MyScrumMaster", null, (_, _) => ShowAbout())
        ]);
        // The sections have the same names as in the dashboard sidebar.
        _contextMenu.Items.AddRange(
        [
            _statusItem,
            new ToolStripSeparator(),
            SectionLabel("WORKSPACE"),
            new ToolStripMenuItem("Open Dashboard", null, (_, _) => OpenPage(string.Empty)),
            _tasksItem,
            _conflictsItem,
            _chatItem,
            _refreshItem,
            new ToolStripSeparator(),
            SectionLabel("MANAGEMENT"),
            _repositoriesItem,
            _serversItem,
            _notificationsItem,
            new ToolStripSeparator(),
            SectionLabel("TOOLS && SUPPORT"),
            _updatesItem,
            help,
            new ToolStripSeparator(),
            _signInItem,
            _signOutItem,
            new ToolStripMenuItem("Exit", null, (_, _) => ExitApplication())
        ]);
        // Windows keeps an empty column for check marks, also in menus that have none.
        _contextMenu.ShowImageMargin = false;
        foreach (var item in new[] { _tasksItem, _conflictsItem, _repositoriesItem, help })
            ((ToolStripDropDownMenu)item.DropDown).ShowImageMargin = false;
        _contextMenu.Opening += (_, _) => BuildMenu();
        BuildMenu();

        // Creating a control above installed the WinForms context; live events arrive on other threads.
        _uiContext = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();

        _notifyIcon = new NotifyIcon
        {
            Text = "MyScrumMaster",
            ContextMenuStrip = _contextMenu,
            Visible = true
        };
        _notifyIcon.MouseClick += (_, e) =>
        {
            if (e.Button != MouseButtons.Left)
                return;
            _contextMenu.Show(Cursor.Position);
            // Windows closes the menu on a click elsewhere only when it is in the foreground.
            SetForegroundWindow(_contextMenu.Handle);
        };
        _notifyIcon.BalloonTipClicked += (_, _) => _notificationClick?.Invoke();
        UpdateTrayIcon(TrayHealthState.Disconnected);

        _timer.Tick += (_, _) => RefreshAll();
        _timer.Start();
        _summaryTimer.Tick += (_, _) => ShowTeamSummary();
        _summaryTimer.Start();

        if (updated)
        {
            OpenUpdateWindow().ShowStep(
                "Updated successfully",
                "You have the newest version. Restart your AI tools so that they use it too.",
                Theme.Success,
                ("See What's New", () =>
                {
                    CloseUpdateWindow();
                    OpenPage("updates");
                }),
                ("Close", CloseUpdateWindow));
        }

        if (!CliConfigStore.Load().HasCredentials())
        {
            _uiContext.Post(_ => StartWithoutAccount(), null);
        }
        else if (!updated) // The update window is at the same place and already shows that the app started.
        {
            _start = new StartForm();
            _start.FormClosed += (_, _) => _start = null;
            _start.Show();
        }

        RefreshAll();
    }

    private void StartWithoutAccount()
    {
        if (CliConfigStore.Load().SetupGuideDone)
            SignIn();
        else
            OpenSetupGuide();
    }

    private void RefreshAll()
    {
        _planChanged = true;
        _ = RefreshAsync();
    }

    private void OnLiveChange(bool planChanged)
        => _uiContext.Post(async _ =>
        {
            _planChanged |= planChanged;
            if (_liveRefreshQueued || _isDisposed)
                return;

            // One plan sync raises an event per task, so wait briefly and reload once.
            _liveRefreshQueued = true;
            await Task.Delay(500);
            _liveRefreshQueued = false;
            await RefreshAsync();
        }, null);

    private void OnTaskAssigned(TaskAssignedDto task)
        => NotifyLive($"{task.ProjectName}: {task.AssignedBy} gave you a task", task.Title, () => OpenInBrowser(_config.ServerUrl), AlertSound.Task);

    private void OnMessage(ProjectMessageDto message)
        => _uiContext.Post(_ => HandleMessage(message), null);

    private void OnMemberLeft(ProjectMemberLeftDto left)
    {
        // Reloads the projects, so everything about this one disappears for the person who left.
        OnLiveChange(true);
        bool IsMe(string? email) => string.Equals(email, _config.DeveloperEmail, StringComparison.OrdinalIgnoreCase);
        var removed = left.RemovedBy is not null;
        if (IsMe(left.RemovedBy) || (IsMe(left.Member.Email) && !removed))
            return;

        var (title, text) = IsMe(left.Member.Email)
            ? ($"{left.ProjectName}: you were removed", "You no longer see its tasks, messages, and alerts.")
            : ($"{left.ProjectName}: {left.Member.DisplayName ?? left.Member.Email} {(removed ? "was removed" : "left")}", "Their tasks stay in the plan.");
        NotifyLive(title, text, () => OpenInBrowser(_config.ServerUrl), AlertSound.MemberLeft);
    }

    private void HandleMessage(ProjectMessageDto message)
    {
        if (_isDisposed)
            return;

        _ = _chat?.ReloadAsync();
        if (string.Equals(message.AuthorEmail, _config.DeveloperEmail, StringComparison.OrdinalIgnoreCase) || _chat?.IsReading(message) == true)
            return;

        var place = (message.ProjectId, message.PlanItemId);
        _unread[place] = _unread.GetValueOrDefault(place) + 1;
        _chat?.ShowUnread();

        var author = message.AuthorName ?? message.AuthorEmail;
        var mentioned = message.IsMentioned(_config.DeveloperEmail);
        NotifyLive(
            message.PlanItemTitle is null
                ? $"{message.ProjectName}: {(mentioned ? $"{author} mentioned you" : $"message from {author}")}"
                : $"{author} {(mentioned ? "mentioned you on" : "on")} {message.PlanItemTitle}",
            _config.ShowMessageText ? message.Text : "Click here to read the message.",
            () => OpenChat(message),
            AlertSound.Message);
    }

    /// <param name="openAt">Opens where this message was written: the team chat, or the notes of a task.</param>
    private void OpenChat(ProjectMessageDto? openAt = null)
    {
        if (_session is null)
        {
            SignIn();
            return;
        }

        if (_chat is null)
        {
            _chat = new ChatForm(_session.Api, _config, openAt, _team, _unread, (projects, online) =>
                UpdateConfig(config => (config.ChatShowsProjects, config.ChatShowsOnline) = (projects, online)));
            _chat.FormClosed += (_, _) => _chat = null;
            _chat.Show();
        }
        else if (openAt is not null)
        {
            _chat.GoTo(openAt);
        }
        if (_chat.WindowState == FormWindowState.Minimized)
            _chat.WindowState = FormWindowState.Normal;
        _chat.Activate();
    }

    private void NotifyLive(string title, string text, Action onClick, AlertSound sound)
        => _uiContext.Post(_ =>
        {
            if (_isDisposed)
                return;
            Notify(title, text, ToolTipIcon.Info, onClick, sound);
        }, null);

    private async Task RefreshAsync()
    {
        if (_isDisposed)
            return;
        if (_isRefreshing)
        {
            _refreshAgain = true;
            return;
        }

        _isRefreshing = true;
        try
        {
            _refreshAgain = false;
            await LoadAsync();
            if (_failures >= FailuresUntilOffline && _session is not null)
                Notify("You are connected again", "Alerts from your team arrive again.", ToolTipIcon.Info, () => OpenInBrowser(_config.ServerUrl), AlertSound.Status);
            _failures = 0;
        }
        catch (Exception) when (_isDisposed || _shutdown.IsCancellationRequested)
        {
        }
        catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.Unauthorized)
        {
            var disabled = MsmApiClient.IsAccountDisabled(ex);
            SetStatus(TrayHealthState.Disconnected, disabled ? "Account disabled. Contact your administrator" : "Signed out. Sign in again");
            StopReading();
            _chat?.Close();
            // Once per token: the timer keeps trying, because a disabled account can be enabled again.
            if (_session is not null && _rejectedSessionKey != _session.Key)
            {
                _rejectedSessionKey = _session.Key;
                if (disabled)
                    Notify("Your account has been disabled", "Contact your administrator. The app connects again by itself when they enable it.", ToolTipIcon.Warning, () => { }, AlertSound.Status);
                else
                    Notify("You were signed out", "Your access token expired or was removed. Click here to sign in again.", ToolTipIcon.Warning, () => SignIn(), AlertSound.Status);
            }
        }
        catch (HttpRequestException ex) when (ex.StatusCode is not null)
        {
            SetStatus(TrayHealthState.Disconnected, $"The server answered with an error ({(int)ex.StatusCode})");
        }
        catch (Exception)
        {
            SetStatus(TrayHealthState.Disconnected, NetworkInterface.GetIsNetworkAvailable() ? $"Cannot reach {_config.ServerUrl}" : "You are offline");
            if (++_failures >= FailuresUntilOffline)
                StopReading();
            if (_failures == FailuresUntilOffline)
                Notify("You are offline", "The app cannot reach your server, so alerts are paused and your repositories are not read. It keeps trying and tells you when it is back.", ToolTipIcon.Warning, RefreshAll, AlertSound.Status);
        }
        finally
        {
            _isRefreshing = false;
            if (!_isDisposed)
                _timer.Interval = (int)(_session is { Projects.Count: > 0, Live.IsConnected: true } ? LiveInterval : PollInterval).TotalMilliseconds;
            if (_refreshAgain && !_isDisposed)
                _ = RefreshAsync();
        }
    }

    private async Task LoadAsync()
    {
        // Read every time because 'msm login' can change the same file.
        _config = CliConfigStore.Load();
        _summaryTimer.Interval = (int)(_config.TeamNewsAtOnce ? NewsInterval : SummaryInterval).TotalMilliseconds;
        if (!_config.HasCredentials())
        {
            CloseSession();
            SetStatus(TrayHealthState.Disconnected, "Not signed in");
            return;
        }

        var session = OpenSession();
        // Nothing is read while the server is away or refuses the token; removed repositories stop at once.
        var paused = _failures >= FailuresUntilOffline || _rejectedSessionKey == session.Key;
        session.Watchers.Update(paused ? [] : _config.WatchedRepositories);

        var activity = await session.Api.GetTeamActivityAsync(null, null, _shutdown.Token);
        if (session != _session)
            return;
        _rejectedSessionKey = null;
        if (paused)
            session.Watchers.Update(_config.WatchedRepositories);
        ShowActivity(session, activity.ActiveDevelopers);
        if (_planChanged)
        {
            _planChanged = false;
            try
            {
                await LoadPlanAsync(session);
            }
            catch
            {
                _planChanged = true;
                throw;
            }
        }

        // Catches up after a lost live connection.
        _ = _chat?.ReloadAsync();

        await WarnBeforeTokenExpiresAsync(session);
        await OfferUpdateAsync(session);

        try
        {
            await session.Live.EnsureJoinedAsync(session.Projects.Keys, _shutdown.Token);
        }
        catch (Exception) when (!_shutdown.IsCancellationRequested)
        {
            // Without the live connection the timer keeps reloading every 15 seconds.
        }
    }

    private async Task<PatSummaryDto?> FindTokenAsync(MsmApiClient api, string token)
        => (await api.GetTokensAsync(_shutdown.Token)).Find(t => token.StartsWith(t.TokenPrefix, StringComparison.Ordinal));

    private async Task WarnBeforeTokenExpiresAsync(Session session)
    {
        if (string.IsNullOrWhiteSpace(_config.PersonalAccessToken))
            return;

        if (session.TokenExpiresAtUtc is null)
        {
            var token = await FindTokenAsync(session.Api, _config.PersonalAccessToken);
            session.TokenExpiresAtUtc = token?.ExpiresAtUtc ?? DateTime.MaxValue;
        }

        var daysLeft = (session.TokenExpiresAtUtc.Value - DateTime.UtcNow).TotalDays;
        var warning = daysLeft <= 1 ? 1 : daysLeft <= 3 ? 3 : int.MaxValue;
        if (warning >= session.LastExpiryWarningDays || session != _session)
            return;

        session.LastExpiryWarningDays = warning;
        Notify(
            daysLeft <= 1 ? "Your sign-in ends within a day" : "Your sign-in ends in less than 3 days",
            "Click here to sign in again and keep getting team alerts.",
            ToolTipIcon.Warning,
            () => SignIn(),
            AlertSound.Status);
    }

    private static AppUpdater CreateUpdater(HttpClient http) => new(http, AppContext.BaseDirectory);

    private void SetUpdateSchedule(int days)
        => ShowDialogOnce(() =>
        {
            if (days == 0 && !MessageDialog.Ask(
                "Stay on this version and stop checking for new ones?\n\nThis is not recommended. You will not get security fixes, and the app can stop working when your server changes. You can still use Updates > Check Now at any time.",
                "Stay on This Version", risky: true))
            {
                return;
            }

            UpdateConfig(config => config.UpdateCheckDays = days);
        });

    /// <summary>Checks as often as the user chose. Nothing is installed until the user clicks.</summary>
    private async Task OfferUpdateAsync(Session session)
    {
        var now = DateTime.UtcNow;
        // A game, film, or presentation is not interrupted; the next refresh tries again.
        if (!_config.IsUpdateCheckDue(now) || session.NextUpdateCheckUtc > now || IsFullScreenInUse())
            return;
        session.NextUpdateCheckUtc = now + UpdateRetryInterval;

        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
            var apps = await CreateUpdater(http).FindAsync(_config.ServerUrl, cancellationToken: _shutdown.Token);
            if (session != _session)
                return;

            var config = CliConfigStore.Load();
            config.LastUpdateCheckUtc = now;
            CliConfigStore.Save(config);
            if (apps.Count > 0 && !_isUpdating)
                OfferUpdate(OpenUpdateWindow(), apps);
        }
        catch (Exception ex) when (IsUpdateError(ex) && !_shutdown.IsCancellationRequested)
        {
            // Tried again in an hour; the menu item shows the error when the user asks.
        }
    }

    private UpdateForm OpenUpdateWindow()
    {
        if (_update is null)
        {
            _update = new UpdateForm();
            _update.FormClosed += (_, _) => _update = null;
        }
        return _update;
    }

    private void CloseUpdateWindow() => _update?.Close();

    private void OfferUpdate(UpdateForm window, List<AppUpdater.OutdatedApp> apps)
    {
        window.ShowStep(
            "A new version is ready",
            $"The download is {apps.Sum(a => a.SizeBytes) / 1024 / 1024} MB. The app restarts by itself, and you stay signed in.",
            Theme.Success,
            ("Update Now", () => _ = UpdateAppAsync(ask: false)),
            ("Later", CloseUpdateWindow));
    }

    /// <summary>Shows every step in one window: checking, the offer, the download, and what went wrong. The new version then says that it is finished.</summary>
    private async Task UpdateAppAsync(bool ask)
    {
        if (_isUpdating)
        {
            _update?.Activate();
            return;
        }

        var serverUrl = _config.ServerUrl;
        if (!AppUpdater.IsAllowed(serverUrl))
        {
            MessageDialog.ShowWarning($"Updates need a server with https. {serverUrl} does not use it, so download the new version from CLI & Tray in the dashboard.");
            return;
        }

        _isUpdating = true;
        // The timeout covers only the wait for an answer, not the download itself.
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(_shutdown.Token);
        limit.CancelAfter(TimeSpan.FromMinutes(15));
        var window = OpenUpdateWindow();
        void Stop(object? sender, FormClosedEventArgs e) => limit.Cancel();
        window.FormClosed += Stop;
        try
        {
            window.ShowStep("Checking for a new version...", "This takes a few seconds.", Theme.Success, ("Cancel", CloseUpdateWindow));
            window.Activate();

            var updater = CreateUpdater(http);
            var apps = await updater.FindAsync(serverUrl, cancellationToken: limit.Token);
            if (apps.Count == 0)
            {
                window.ShowStep("You are up to date", "You have the version that your server offers.", Theme.Success, ("Close", CloseUpdateWindow));
                return;
            }

            if (ask)
            {
                OfferUpdate(window, apps);
                return;
            }

            window.ShowStep("Downloading the update...", string.Empty, Theme.Success, ("Cancel", CloseUpdateWindow));
            window.ShowProgress(0);
            var exePath = Environment.ProcessPath; // Read now: the update renames the running file.
            await updater.InstallAsync(apps, new Progress<double>(part =>
            {
                if (!window.IsDisposed)
                    window.ShowProgress(part);
            }), limit.Token);
            RestartPath = exePath;
            ExitApplication();
        }
        catch (Exception ex) when (IsUpdateError(ex))
        {
            // Closed means that the user stopped it.
            if (!window.IsDisposed)
            {
                window.ShowStep(
                    "The update was not installed",
                    $"Your current version keeps working. {(ex is OperationCanceledException ? "The server did not answer in time." : ex.Message)}",
                    Theme.Warning,
                    ("Try Again", () => _ = UpdateAppAsync(ask: false)),
                    ("Close", CloseUpdateWindow));
            }
        }
        finally
        {
            window.FormClosed -= Stop;
            _isUpdating = false;
        }
    }

    /// <summary>AI tools connect through msm.exe, and people who only downloaded the tray app do not have it.</summary>
    private async Task DownloadCliAsync()
    {
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
            var updater = CreateUpdater(http);
            var apps = await updater.FindAsync(_config.ServerUrl, addCli: true, _shutdown.Token);
            // The running tray app is updated only when the user asks.
            await updater.InstallAsync(apps.FindAll(a => !a.Path.Equals(Environment.ProcessPath, StringComparison.OrdinalIgnoreCase)), cancellationToken: _shutdown.Token);
        }
        catch (Exception ex) when (IsUpdateError(ex))
        {
            // The caller explains how to get msm.exe by hand.
        }
    }

    private static bool IsUpdateError(Exception ex)
        => ex is HttpRequestException or OperationCanceledException or IOException or InvalidDataException or UnauthorizedAccessException or System.Text.Json.JsonException;

    private async Task LoadPlanAsync(Session session)
    {
        // The shared API key has no user, so it has no projects or tasks; the timer keeps its activity current.
        if (string.IsNullOrWhiteSpace(_config.PersonalAccessToken))
        {
            return;
        }

        var projects = await session.Api.GetProjectsAsync(_shutdown.Token);
        session.Projects = projects.ToDictionary(p => p.RepositoryName, p => p.Name, StringComparer.OrdinalIgnoreCase);
        var plans = await Task.WhenAll(session.Projects.Keys.Select(name => session.Api.GetProjectPlanAsync(name, _shutdown.Token)));
        if (session != _session)
            return;

        var projectIds = projects.Select(p => p.Id).ToHashSet();
        foreach (var place in _unread.Keys.Where(p => !projectIds.Contains(p.ProjectId)).ToList())
            _unread.Remove(place);
        _chat?.RemoveOtherProjects(projectIds);

        var tasks = plans.SelectMany(plan => plan).ToList();
        session.Digest.ObservePlan(session.Projects, tasks);
        _myTasks = [.. tasks
            .Where(t => t.Status != PlanItemStatus.Done
                        && string.Equals(t.AssigneeEmail, _config.DeveloperEmail, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(t => t.Status)
            .ThenBy(t => t.Title)];
    }

    private void ShowActivity(Session session, List<DeveloperActivitySummaryDto> developers)
    {
        var active = developers.Where(d => d.Status == ActivityStatus.Active).ToList();
        session.Digest.ObserveActivity(developers);
        _team = developers;
        _chat?.ShowTeam(developers);

        _conflicts = ConflictDetector.Detect(developers);
        // Only conflicts with my own files interrupt me; the menu lists the others too.
        var mine = _conflicts.Where(IsMine).ToList();
        var fresh = mine.Where(c => !_knownConflicts.Contains(c.Key)).ToList();
        _knownConflicts.Clear();
        _knownConflicts.UnionWith(mine.Select(c => c.Key));

        if (fresh.Count > 0)
        {
            var lines = fresh.Take(3).Select(c => $"{Shorten(c.NamesExcept(_config.DeveloperEmail), 40)}: {ShortenPath(c.File, 40)}");
            var more = fresh.Count > 3 ? $"\nand {fresh.Count - 3} more" : string.Empty;
            var projects = fresh.Select(c => session.Digest.ProjectName(c.Repository)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            Notify(
                $"{(projects.Count == 1 ? projects[0] : $"{projects.Count} projects")}: someone is editing the same file as you",
                string.Join('\n', lines) + more,
                ToolTipIcon.Warning,
                () => OpenInBrowser(_config.ServerUrl),
                AlertSound.Conflict);
        }

        var people = active.Select(d => d.DeveloperEmail).Distinct(StringComparer.OrdinalIgnoreCase).Count();
        if (mine.Count > 0)
            SetStatus(TrayHealthState.Conflict, $"{mine.Count} {(mine.Count == 1 ? "conflict" : "conflicts")} with your files");
        else
            SetStatus(TrayHealthState.Connected, $"Connected · {people} active {(people == 1 ? "developer" : "developers")}");
    }

    private void ShowTeamSummary()
    {
        // Taken even when turned off, so turning it on later does not report old changes.
        var news = _session?.Digest.TakeNews();
        if (news is not null && _config.TeamSummary)
            Notify(news.Title, news.Text, ToolTipIcon.Info, () => OpenInBrowser(_config.ServerUrl), AlertSound.Activity);
    }

    private void Notify(string title, string text, ToolTipIcon icon, Action onClick, AlertSound sound)
    {
        if (_config.TeamNewsAtOnce)
        {
            _summaryTimer.Stop();
            _summaryTimer.Start();
        }
        // Windows cuts longer text without a sign that something is missing.
        title = Shorten(title, 63);
        text = Shorten(text, 250);
        if (NotificationForm.CanShow)
        {
            NotificationForm.Show(title, text, icon == ToolTipIcon.Warning ? Theme.Warning : Theme.Success, onClick);
        }
        else
        {
            // Windows shows only the newest one, so a click always belongs to it.
            _notificationClick = onClick;
            SilentBalloon.Show(_notifyIcon, title, text, icon);
        }

        if (_soundItem.Checked)
        {
            // PlaySync on another thread: Play() lets the sound data move in memory while Windows reads it.
            _ = Task.Run(() =>
            {
                using var player = new SoundPlayer(new MemoryStream(AlertSounds.CreateWav(sound)));
                player.PlaySync();
            });
        }
    }

    private bool IsMine(FileConflict conflict)
        => string.IsNullOrWhiteSpace(_config.DeveloperEmail) || conflict.Involves(_config.DeveloperEmail);

    private Session OpenSession()
    {
        var key = string.Join('\n', _config.ServerUrl, _config.PersonalAccessToken, _config.ApiKey, _config.DeveloperEmail);
        if (_session?.Key == key)
            return _session;

        CloseSession();
        var http = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        var api = new MsmApiClient(http, _config);
        _planChanged = true;
        return _session = new Session(key, http, api, new LiveUpdatesClient(_config, OnLiveChange, OnTaskAssigned, OnMessage, OnMemberLeft), new RepositoryWatchers(_config, api), new TeamDigest(_config.DeveloperEmail));
    }

    private void CloseSession()
    {
        _chat?.Close();
        _session?.Close();
        _session = null;
        _unread.Clear();
        ClearTeamData();
    }

    /// <summary>Without a connection or an account, the last known state would be wrong, so it is removed too.</summary>
    private void StopReading()
    {
        _session?.Watchers.Update([]);
        ClearTeamData();
    }

    private void ClearTeamData()
    {
        _myTasks = [];
        _conflicts = [];
        _team = null;
        _chat?.ShowTeam(null);
        _knownConflicts.Clear();
        _planChanged = true;
    }

    private void SetStatus(TrayHealthState state, string statusText)
    {
        if (_isDisposed)
            return;

        var accent = UpdateTrayIcon(state);
        _start?.ShowResult(statusText, accent);
        var logo = _statusItem.Image;
        _statusItem.Image = Theme.CreateLogo(_contextMenu.LogicalToDeviceUnits(30), accent);
        logo?.Dispose();
        _statusItem.Text = Escape($"MyScrumMaster\n{statusText}");
        _notifyIcon.Text = Shorten($"MyScrumMaster: {statusText}", 63);
    }

    private void BuildMenu()
    {
        var rejected = _session is not null && _rejectedSessionKey == _session.Key;
        _signInItem.Visible = rejected || !_config.HasCredentials();
        _signOutItem.Visible = _config.HasCredentials();
        _signInItem.Text = rejected ? "Sign In Again..." : "Sign In...";
        // Without an account these have nothing to show.
        var signedIn = _config.HasCredentials() && !rejected;
        foreach (var item in new[] { _refreshItem, _repositoriesItem, _notificationsItem })
            item.Visible = signedIn;
        // The last known tasks and conflicts can be wrong while the server is away.
        foreach (var item in new[] { _tasksItem, _conflictsItem, _chatItem })
            item.Visible = signedIn && _currentState != TrayHealthState.Disconnected;
        _messageTextItem.Checked = _config.ShowMessageText;
        foreach (var (show, atOnce, item) in _newsSchedule)
            item.Checked = show == _config.TeamSummary && (!show || atOnce == _config.TeamNewsAtOnce);
        foreach (var (days, item) in _updateSchedule)
            item.Checked = days == _config.UpdateCheckDays;

        _tasksItem.Text = $"My Tasks ({_myTasks.Count})";
        FillMenu(_tasksItem, "No open tasks assigned to you", _myTasks.Select(task =>
        {
            return new ToolStripMenuItem(Escape($"[{TeamDigest.StatusLabel(task.Status)}] {Shorten(task.Title, 70)}"), null, (_, _) => OpenInBrowser(_config.ServerUrl))
            {
                ToolTipText = string.Join(" / ", new[] { task.RepositoryName, task.Milestone, task.Section }.Where(v => !string.IsNullOrEmpty(v)))
            };
        }));

        _conflictsItem.Text = $"Conflicts ({_conflicts.Count})";
        FillMenu(_conflictsItem, "No one is editing the same files", _conflicts.OrderByDescending(IsMine).Select(conflict =>
            new ToolStripMenuItem(
                Escape($"{ShortenPath(conflict.File, 50)} · {Shorten(string.Join(", ", conflict.Editors.Values), 50)}"),
                null,
                (_, _) => OpenInBrowser(_config.ServerUrl))
            {
                ToolTipText = conflict.Repository
            }));

        var repositories = _config.WatchedRepositories;
        _repositoriesItem.Text = $"Repositories ({repositories.Count})";
        FillMenu(_repositoriesItem, "No repositories yet", repositories.Select(BuildRepositoryItem));
        _repositoriesItem.DropDownItems.Add(new ToolStripSeparator());
        _repositoriesItem.DropDownItems.Add(new ToolStripMenuItem("Add Repository...", null, async (_, _) => await AddRepositoryAsync()));

        BuildServersMenu();
    }

    private void BuildServersMenu()
    {
        var others = _config.OtherServers.OrderBy(s => s.ServerUrl, StringComparer.OrdinalIgnoreCase).ToList();
        FillMenu(_serversItem, string.Empty, others
            .Select(server => new ToolStripMenuItem(Escape(server.ServerUrl), null, (_, _) => SwitchServer(server.ServerUrl))
            {
                ToolTipText = $"Switch to this server ({server.DeveloperEmail})"
            })
            .Prepend(new ToolStripMenuItem(Escape(_config.ServerUrl)) { Checked = true, ToolTipText = _config.DeveloperEmail }));

        var remove = new ToolStripMenuItem("Remove Server") { Enabled = others.Count > 0 };
        remove.DropDownItems.AddRange([.. others.Select(server =>
            new ToolStripMenuItem(Escape(server.ServerUrl), null, (_, _) => RemoveServer(server.ServerUrl)))]);
        _serversItem.DropDownItems.AddRange(
        [
            new ToolStripSeparator(),
            new ToolStripMenuItem("Add Server...", null, (_, _) => SignIn(addServer: true)),
            new ToolStripMenuItem("Edit Current Server...", null, (_, _) => SignIn()),
            remove
        ]);
    }

    // Ignored while a dialog is open: that dialog still edits the server it was opened for.
    private void SwitchServer(string serverUrl)
        => ShowDialogOnce(() =>
        {
            // Stops requests to the previous server now instead of waiting for them to time out.
            CloseSession();
            UpdateConfig(config => config.UseServer(serverUrl));
        });

    private void RemoveServer(string serverUrl)
        => ShowDialogOnce(() =>
        {
            if (MessageDialog.Ask(
                $"Remove {serverUrl} from this computer? Its saved token and repository list are deleted here. Nothing changes on the server.",
                "Remove Server", risky: true))
            {
                UpdateConfig(config => config.OtherServers.RemoveAll(s => s.IsServer(serverUrl)));
            }
        });

    private ToolStripMenuItem BuildRepositoryItem(string path)
    {
        var problem = _session is null ? "sign in to start" : _failures >= FailuresUntilOffline ? "paused, offline" : _session.Watchers.GetProblem(path);
        var item = new ToolStripMenuItem(Escape(Path.GetFileName(path) + (problem is null ? string.Empty : $" ({problem})")))
        {
            ToolTipText = path
        };

        item.DropDownItems.Add(new ToolStripMenuItem("Connect AI Tools...", null, async (_, _) => await ConnectToolsAsync(path)));
        item.DropDownItems.Add(new ToolStripMenuItem("Stop Watching", null, (_, _) => UpdateConfig(config => config.WatchedRepositories.Remove(path))));
        return item;
    }

    private static ToolStripLabel SectionLabel(string text)
        => new(text) { Font = new Font("Segoe UI", 7.5f, FontStyle.Bold), ForeColor = Theme.Muted };

    private void OpenSetupGuide()
    {
        if (_setupGuide is null)
        {
            _setupGuide = new SetupGuideForm(CreateSetupSteps());
            _setupGuide.FormClosed += (_, _) =>
            {
                _setupGuide = null;
                // After an install, the installed app continues the guide.
                if (RestartPath is null && !_isDisposed)
                    UpdateConfig(config => config.SetupGuideDone = true);
            };
            _setupGuide.Show();
        }
        _setupGuide.Activate();
    }

    private List<SetupGuideForm.Step> CreateSetupSteps()
    {
        var steps = new List<SetupGuideForm.Step>();
        if (AppInstaller.IsNeeded(CliConfigStore.Load().InstallFolder))
        {
            steps.Add(new(
                "Install the app",
                () => $"This puts MyScrumMaster in a permanent folder and adds it to the Start menu. You can choose the folder.\n\nDefault: {AppInstaller.DefaultFolder}\n\nThe app then starts again from there and continues this guide.",
                "Choose Folder and Install...",
                InstallAppAsync));
        }

        steps.AddRange(
        [
            new(
                "Sign in",
                () => CliConfigStore.Load() is { } config && config.HasCredentials()
                    ? $"You are signed in as {config.DeveloperEmail} at {config.ServerUrl}."
                    : "Enter the address of your team's server and approve the sign-in on the website. No account yet? You can create one there.",
                "Sign In...",
                () =>
                {
                    SignIn();
                    return Task.CompletedTask;
                },
                () => CliConfigStore.Load().HasCredentials()),
            new(
                "Add your repository",
                () => "Choose the project you work in from the Git repositories on this computer. MyScrumMaster reads the names of the files you change, never their contents, and shows them to your team.\n\nIf there is no project for it yet, the app offers to create one."
                    + (CliConfigStore.Load().WatchedRepositories is { Count: > 0 } repositories ? $"\n\nAdded: {string.Join(", ", repositories.Take(5).Select(Path.GetFileName))}" : string.Empty),
                "Choose Repository...",
                AddRepositoryAsync,
                () => CliConfigStore.Load().WatchedRepositories.Count > 0,
                () => CliConfigStore.Load().HasCredentials() ? null : "Sign in first."),
            new(
                "Connect your AI tools",
                () => "Claude Code, Cursor, Codex, Antigravity, and OpenCode can read the shared plan and check for overlapping work before they write code.\n\nThe app checks which of them are on this computer, and you choose. It shows every change to your files before it makes it.",
                "Check My AI Tools...",
                () => ConnectToolsAsync(CliConfigStore.Load().WatchedRepositories[^1]),
                () => _toolsConnected,
                () => CliConfigStore.Load().WatchedRepositories.Count == 0 ? "Add a repository first." : null),
            new(
                "You are ready",
                () => """
                    • The app runs next to the clock. If you do not see it, open the ^ arrow and drag it out.
                    • Click it for your tasks, the team chat, and settings.
                    • Green means connected, red means someone edits the same file as you, and yellow means offline.
                    • Restart your AI tool, then ask it: "Show me the project plan."

                    You can open this guide again under Help > Setup Guide.
                    """)
        ]);
        return steps;
    }

    private async Task InstallAppAsync()
    {
        string? folder = null;
        ShowDialogOnce(() =>
        {
            Directory.CreateDirectory(AppInstaller.DefaultFolder);
            using var dialog = new FolderBrowserDialog
            {
                Description = "Choose where to install MyScrumMaster",
                UseDescriptionForTitle = true,
                SelectedPath = AppInstaller.DefaultFolder
            };
            if (dialog.ShowDialog() == DialogResult.OK)
                folder = dialog.SelectedPath;
        });
        if (folder is null)
            return;

        try
        {
            var installed = await Task.Run(() => AppInstaller.Install(folder));
            UpdateConfig(config => config.InstallFolder = folder);
            RestartPath = installed;
            ExitApplication();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or COMException)
        {
            MessageDialog.ShowWarning($"The app could not be installed there: {ex.Message}");
        }
    }

    private void OpenPage(string path) => OpenInBrowser($"{_config.ServerUrl.TrimEnd('/')}/{path}");

    private void ShowAbout()
        => ShowDialogOnce(() =>
        {
            // The programs have no version number; the start of the checksum tells two builds apart.
            using var exe = File.OpenRead(Environment.ProcessPath!);
            var build = Convert.ToHexStringLower(SHA256.HashData(exe))[..8];
            MessageDialog.ShowInfo(
                $"""
                MyScrumMaster Tray
                One shared plan and live alerts for your team and its AI agents.

                Build: {build}
                Installed: {File.GetLastWriteTime(exe.Name):yyyy-MM-dd HH:mm}
                Server: {_config.ServerUrl}
                Account: {(_config.HasCredentials() ? _config.DeveloperEmail : "Not signed in")}

                The contents of your files are never sent to the server.
                """);
        });

    private static void FillMenu(ToolStripMenuItem parent, string emptyText, IEnumerable<ToolStripMenuItem> items)
    {
        foreach (var old in parent.DropDownItems.Cast<ToolStripItem>().ToList())
            old.Dispose();

        var all = items.ToList();
        parent.DropDownItems.AddRange([.. all.Take(MaxMenuItems)]);
        if (all.Count == 0)
            parent.DropDownItems.Add(new ToolStripMenuItem(emptyText) { Enabled = false });
        if (all.Count > MaxMenuItems)
            parent.DropDownItems.Add(new ToolStripMenuItem($"{all.Count - MaxMenuItems} more in the dashboard") { Enabled = false });
    }

    private void SignIn(bool addServer = false)
        => ShowDialogOnce(() =>
        {
            using var form = new LoginForm(addServer);
            if (form.ShowDialog() != DialogResult.OK)
                return;

            RefreshAll();
            // The browser may be signed in to another account than the person expects.
            Notify("You are signed in", $"Account: {CliConfigStore.Load().DeveloperEmail}. Alerts from your team will appear here.", ToolTipIcon.Info, () => OpenInBrowser(_config.ServerUrl), AlertSound.Status);
        });

    private async Task SignOutAsync()
    {
        var account = CliConfigStore.Load();
        var confirmed = false;
        ShowDialogOnce(() => confirmed = MessageDialog.Ask(
            $"Sign out of {account.ServerUrl}?\n\nThe access token is removed from this computer and from the server. msm and your AI tools use the same token, so they are signed out here too. Your repository list on this computer is cleared; the repositories themselves do not change.",
            "Sign Out", risky: true));
        if (!confirmed)
            return;

        // Closed first, so the removed token is not reported as an unexpected sign-out.
        CloseSession();
        _toolsConnected = false;
        UpdateConfig(config =>
        {
            if (config.IsServer(account.ServerUrl))
                config.SignOut();
        });

        if (await TryRevokeTokenAsync(account))
            Notify("You are signed out", "Click here to sign in again.", ToolTipIcon.Info, () => SignIn(), AlertSound.Status);
        else
            Notify(
                "Signed out on this computer only",
                "The server could not remove the token. Click here to open the dashboard and remove it under Tokens (PAT).",
                ToolTipIcon.Warning,
                () => OpenInBrowser(account.ServerUrl),
                AlertSound.Status);
    }

    private async Task<bool> TryRevokeTokenAsync(CliConfig account)
    {
        // The shared API key belongs to the server, not to this user.
        if (string.IsNullOrWhiteSpace(account.PersonalAccessToken))
            return true;

        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
            var api = new MsmApiClient(http, account);
            if (await FindTokenAsync(api, account.PersonalAccessToken) is { } token)
                await api.RevokeTokenAsync(token.Id, _shutdown.Token);
            return true;
        }
        catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.Unauthorized)
        {
            return true; // Already expired or removed.
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or System.Text.Json.JsonException)
        {
            return false;
        }
    }

    private async Task AddRepositoryAsync()
    {
        string? selected = null;
        ShowDialogOnce(() =>
        {
            using var picker = new RepositoryPickerForm(
                CliConfigStore.Load().WatchedRepositories,
                token => _session?.Api.GetProjectsAsync(token) ?? Task.FromResult(new List<ProjectSummaryDto>()));
            if (picker.ShowDialog() == DialogResult.OK)
                selected = picker.SelectedPath;
        });
        if (string.IsNullOrWhiteSpace(selected))
            return;

        var repo = await new GitInspector().InspectIdentityAsync(selected);
        var root = Path.GetFullPath(repo.RepoRoot);
        // .git is a file in worktrees and submodules.
        if (!Path.Exists(Path.Combine(root, ".git")))
        {
            MessageDialog.ShowWarning($"{selected} is not inside a Git repository, or Git is not installed.");
            return;
        }

        UpdateConfig(config =>
        {
            if (!config.WatchedRepositories.Contains(root, StringComparer.OrdinalIgnoreCase))
                config.WatchedRepositories.Add(root);
        });
        await OfferProjectAsync(repo.RepositoryName);
    }

    private async Task OfferProjectAsync(string repositoryName)
    {
        if (!_config.HasCredentials())
            return;

        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
            var api = new MsmApiClient(http, _config);
            if (await RepositorySetup.HasProjectAsync(api, repositoryName, _shutdown.Token))
                return;

            var create = false;
            ShowDialogOnce(() => create = MessageDialog.Ask(
                $"You have no project for '{repositoryName}' yet. Create it now?\n\nIf a teammate already created it, choose Not Now and ask them for an invite code.",
                "Create Project", "Not Now"));
            if (!create)
                return;

            var (created, message) = await RepositorySetup.CreateProjectAsync(api, repositoryName, _shutdown.Token);
            if (created)
                MessageDialog.ShowInfo(message);
            else
                MessageDialog.ShowWarning(message);
            RefreshAll();
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or System.Text.Json.JsonException)
        {
            // The repository is saved; the menu already shows when the server cannot be reached.
        }
    }

    private void UpdateConfig(Action<CliConfig> change)
    {
        try
        {
            var config = CliConfigStore.Load();
            change(config);
            CliConfigStore.Save(config);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageDialog.ShowWarning($"Could not save your settings: {ex.Message}");
        }

        _setupGuide?.Reload();
        RefreshAll();
    }

    private async Task ConnectToolsAsync(string path)
    {
        if (ResolveCliExecutable() is null)
            await DownloadCliAsync();
        var msmExe = ResolveCliExecutable();
        if (msmExe is null)
        {
            MessageDialog.ShowWarning("AI tools connect through msm.exe, which was not found. Install it from CLI & Tray in the dashboard, or put it next to msm-tray.exe.");
            return;
        }

        try
        {
            var setup = await RepositorySetup.PlanAsync(path, McpConfigFile.SupportedIdes, msmExe);
            _toolsConnected = setup.Configs.Any(c => c.IsConnected);
            var confirmed = false;
            ShowDialogOnce(() =>
            {
                using var picker = new ToolPickerForm(setup);
                if (picker.ShowDialog() != DialogResult.OK)
                    return;
                setup = setup with { Configs = [.. picker.Chosen] };
                confirmed = MessageDialog.Ask(setup.Describe(), "Apply Changes");
            });
            if (!confirmed)
                return;

            using var report = new StringWriter();
            setup.Apply(report);
            _toolsConnected = true;
            MessageDialog.ShowInfo(report.ToString());
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageDialog.ShowWarning($"Could not finish the setup: {ex.Message}");
        }
    }

    // The tray menu stays usable while a dialog is open, so without this a second one could open behind it.
    private void ShowDialogOnce(Action show)
    {
        if (_dialogOpen)
            return;

        _dialogOpen = true;
        try
        {
            show();
        }
        finally
        {
            _dialogOpen = false;
        }
    }

    private static string Escape(string text) => text.Replace("&", "&&");

    private static string Shorten(string text, int max) => text.Length <= max ? text : text[..(max - 1)] + "…";

    private static string ShortenPath(string path, int max) => path.Length <= max ? path : "…" + path[^(max - 1)..];

    internal static void OpenInBrowser(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo(uri.ToString()) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            MessageDialog.ShowWarning($"Could not open {uri}: {ex.Message}");
        }
    }

    private void ExitApplication()
    {
        _notifyIcon.Visible = false;
        ExitThread();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && !_isDisposed)
        {
            _isDisposed = true;
            _shutdown.Cancel();
            _timer.Dispose();
            _summaryTimer.Dispose();
            _start?.Close();
            CloseUpdateWindow();
            CloseSession();
            _notifyIcon.Dispose();
            _statusItem.Image?.Dispose();
            _contextMenu.Dispose();
            ReleaseCurrentIcon();
        }

        base.Dispose(disposing);
    }

    private Color UpdateTrayIcon(TrayHealthState state)
    {
        var accent = state switch
        {
            TrayHealthState.Connected => Theme.Success,
            TrayHealthState.Conflict => Theme.Danger,
            _ => Theme.Warning
        };
        if (_currentState == state)
            return accent;
        _currentState = state;

        using var bitmap = new Bitmap(16, 16);
        using (var g = Graphics.FromImage(bitmap))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.Transparent);

            using var bgBrush = new SolidBrush(Theme.Surface);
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
        return accent;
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

    /// <summary>True while a full-screen app, a full-screen game, or a presentation is in front.</summary>
    private static bool IsFullScreenInUse()
        => SHQueryUserNotificationState(out var state) == 0 && state is >= 2 and <= 4;

    [DllImport("shell32.dll")]
    private static extern int SHQueryUserNotificationState(out int state);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool DestroyIcon(IntPtr hIcon);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);
}
