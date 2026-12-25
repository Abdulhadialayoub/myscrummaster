using System.Text.Json;
using MSM.CLI.Abstract;
using MSM.CLI.Config;
using MSM.CLI.Watcher;
using MSM.COMMON.Dtos;
using MSM.COMMON.Enums;

namespace MSM.TRAY;

/// <summary>A window for the team chat of each project, with who is online and what they work on, and for the notes of a task that a notification opened.</summary>
internal sealed class ChatForm : ThemedForm
{
    /// <summary>The server accepts messages up to this length.</summary>
    private const int MaxMessageLength = 2000;

    private const int SideWidth = 230;
    private const int CompactSideWidth = 68;

    private readonly IMsmApiClient _api;
    private readonly Dictionary<(Guid ProjectId, Guid? PlanItemId), int> _unread;
    private readonly string? _myEmail;
    private readonly CardList _places = new("places", "Chats", Theme.Surface);
    private readonly CardList _people = new("people", "Who is online", Theme.Surface, subtitleLines: 2);
    private readonly Label _online = CreateHeading("ONLINE");
    private readonly Dictionary<Guid, ProjectSummaryDto> _projects = [];
    private List<DeveloperActivitySummaryDto>? _team;
    private readonly Label _name = CreateTitle();
    private readonly Label _detail = new() { Name = "detail", AutoSize = true, ForeColor = Theme.Muted, UseMnemonic = false, Margin = new Padding(8, 0, 3, 0) };
    private readonly RichTextBox _messages = new()
    {
        Name = "messages",
        AccessibleName = "Messages",
        ScrollBars = RichTextBoxScrollBars.Vertical,
        ReadOnly = true,
        DetectUrls = false,
        BorderStyle = BorderStyle.None,
        BackColor = Theme.Canvas
    };
    private readonly TextBox _text = new()
    {
        Name = "text",
        AccessibleName = "Message",
        PlaceholderText = "Write a message",
        Multiline = true,
        MaxLength = MaxMessageLength,
        BorderStyle = BorderStyle.None,
        BackColor = Theme.Surface
    };
    private readonly Label _error = new() { Name = "error", AutoSize = true, Dock = DockStyle.Fill, ForeColor = Theme.Danger };
    private readonly IconButton _send = new("send", "\uE724") { AccessibleName = "Send" };
    private readonly IconButton _mention = new("mention", "\uE910") { AccessibleName = "Mention a member" };
    private readonly IconButton _emoji = new("emoji", "\uE76E") { AccessibleName = "Add an emoji" };
    private readonly IconButton _projectsButton = new("toggleProjects");
    private readonly IconButton _onlineButton = new("toggleOnline", "\uE77B") { ForeColor = Theme.Muted };
    private readonly System.Windows.Forms.Timer _offlineTimer = new() { Interval = 4000 };
    private readonly ToolTip _tips = new();
    private readonly TableLayoutPanel _projectsSide;
    private readonly TableLayoutPanel _onlineSide;
    private bool _showsProjects;
    private bool _showsOnline;
    private readonly CancellationTokenSource _closed = new();
    private readonly Font _bold;
    private readonly ProjectMessageDto? _openAt;
    private List<Guid>? _shown;

    /// <summary>PlanItemId is null for the project's team chat.</summary>
    private sealed record Place(Guid ProjectId, Guid? PlanItemId)
    {
        public bool Has(ProjectMessageDto message) => message.ProjectId == ProjectId && message.PlanItemId == PlanItemId;
    }

    private Place? Current => (_places.SelectedItem as CardItem)?.Value as Place;

    /// <param name="openAt">Opens where this message was written; without it, the first project's chat.</param>
    /// <param name="team">Same as in <see cref="ShowTeam"/>.</param>
    /// <param name="unread">New messages by place. The window removes a place when the person opens it.</param>
    /// <param name="saveSides">Remembers whether the projects and the online list are shown in full.</param>
    public ChatForm(IMsmApiClient api, CliConfig config, ProjectMessageDto? openAt, List<DeveloperActivitySummaryDto>? team, Dictionary<(Guid ProjectId, Guid? PlanItemId), int> unread, Action<bool, bool> saveSides) : base("MyScrumMaster Chat")
    {
        _api = api;
        _myEmail = config.DeveloperEmail;
        _openAt = openAt;
        _team = team;
        _unread = unread;

        _bold = new Font("Segoe UI Semibold", Font.Size);
        ClientSize = new Size(880, 520);
        MinimumSize = new Size(720, 380);
        StartPosition = FormStartPosition.Manual;
        _name.UseMnemonic = false;
        _tips.SetToolTip(_mention, "Mention a member");
        _tips.SetToolTip(_emoji, "Add an emoji (Win + .)");
        _tips.SetToolTip(_send, "Send (Enter)");
        Disposed += (_, _) =>
        {
            _tips.Dispose();
            _offlineTimer.Dispose();
        };
        _offlineTimer.Tick += (_, _) =>
        {
            _offlineTimer.Stop();
            _onlineButton.Text = string.Empty;
        };

        _showsProjects = config.ChatShowsProjects;
        _showsOnline = config.ChatShowsOnline;
        _projectsSide = CreateSide(DockStyle.Left, CreateHeading("PROJECTS"), _places);
        _onlineSide = CreateSide(DockStyle.Right, _online, _people);
        Controls.Add(CreateColumn(1, CreateHeader(), new ScrollArea(_messages), _error, new MessageBar(_text, _emoji, _mention, _send)));
        Controls.Add(_projectsSide);
        Controls.Add(_onlineSide);

        _projectsButton.Click += (_, _) =>
        {
            _showsProjects = !_showsProjects;
            ShowSides();
            saveSides(_showsProjects, _showsOnline);
        };
        _onlineButton.Click += (_, _) =>
        {
            if (_people.Items.Count == 0)
            {
                ShowOffline();
                return;
            }
            _showsOnline = !_showsOnline;
            ShowSides();
            saveSides(_showsProjects, _showsOnline);
        };

        _places.SelectedIndexChanged += async (_, _) =>
        {
            _name.Text = (_places.SelectedItem as CardItem)?.Title;
            _shown = null;
            _messages.Clear();
            ShowUnread(opened: true);
            ShowPeople();
            if (_people.Items.Count == 0)
                ShowOffline();
            await ReloadAsync();
        };
        _send.Click += async (_, _) => await SendAsync();
        _emoji.Click += (_, _) =>
        {
            _text.Focus();
            EmojiPanel.Open();
        };
        _mention.Click += async (_, _) => await ShowMembersAsync();
        _text.KeyDown += async (_, e) =>
        {
            if (e.KeyCode != Keys.Enter || e.Shift)
                return;
            e.SuppressKeyPress = true;
            await SendAsync();
        };
        Load += async (_, _) =>
        {
            // Not earlier: Windows scales the sizes for the screen first.
            ShowSides();
            var corner = Screen.PrimaryScreen!.WorkingArea;
            Location = new Point(corner.Right - Width - 12, corner.Bottom - Height - 12);
            await ReloadAsync();
        };
        Shown += (_, _) => _text.Focus();
        Activated += (_, _) => ShowUnread(opened: true);
        FormClosed += (_, _) =>
        {
            _closed.Cancel();
            _bold.Dispose();
        };
    }

    private TableLayoutPanel CreateHeader()
    {
        var header = new TableLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 2, Margin = new Padding(0, 0, 0, 12) };
        header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        _name.Margin = new Padding(6, 0, 3, 0);
        header.Controls.Add(_projectsButton, 0, 0);
        header.Controls.Add(_name, 1, 0);
        header.Controls.Add(_detail, 1, 1);
        header.Controls.Add(_onlineButton, 2, 0);
        header.SetRowSpan(_projectsButton, 2);
        header.SetRowSpan(_onlineButton, 2);
        return header;
    }

    private void ShowSides()
    {
        ShowSide(_projectsSide, _places, _showsProjects, isEmpty: false);
        ShowSide(_onlineSide, _people, _showsOnline, isEmpty: _people.Items.Count == 0);
        _projectsButton.SetSideOpen(_showsProjects);
        SetName(_projectsButton, _showsProjects ? "Collapse projects" : "Expand projects");
        SetName(_onlineButton, _people.Items.Count == 0 ? "Nobody is online" : $"{(_showsOnline ? "Collapse" : "Expand")} who is online ({_people.Items.Count})");

        void SetName(IconButton button, string name)
        {
            button.AccessibleName = name;
            _tips.SetToolTip(button, name);
        }
    }

    /// <summary>The window grows or shrinks with the side, so the chat keeps its width and its place on the screen.</summary>
    private void ShowSide(TableLayoutPanel side, CardList list, bool full, bool isEmpty)
    {
        list.SetCompact(!full);
        foreach (var heading in side.Controls.OfType<Label>())
            heading.Visible = full;

        var change = (isEmpty ? 0 : LogicalToDeviceUnits(full ? SideWidth : CompactSideWidth)) - side.Width;
        if (change == 0)
            return;

        var width = Width + change;
        var left = side.Dock == DockStyle.Left ? Left - change : Left;
        if (change > 0)
        {
            var screen = Screen.FromControl(this).WorkingArea;
            left = Math.Max(screen.Left, Math.Min(left, screen.Right - width));
        }

        SuspendLayout();
        side.Width += change;
        side.Enabled = !isEmpty; // Tab skips it while it has no width.
        MinimumSize = new Size(MinimumSize.Width + change, MinimumSize.Height);
        SetBounds(left, Top, width, Height);
        ResumeLayout();
    }

    private static Label CreateHeading(string text)
        => new() { Text = text, AutoSize = true, ForeColor = Theme.Muted, Font = new Font("Segoe UI Semibold", 9f), Margin = new Padding(6, 0, 3, 6) };

    private static TableLayoutPanel CreateSide(DockStyle dock, Label heading, CardList list)
    {
        var side = CreateColumn(1, heading, new ScrollArea(list));
        side.Dock = dock;
        side.Width = SideWidth;
        side.BackColor = Theme.Surface;
        side.Padding = new Padding(8, 18, 0, 8); // The scroll bar needs the right edge.
        return side;
    }

    /// <param name="team">Everybody's current work in all projects, or null while the server cannot be reached.</param>
    public void ShowTeam(List<DeveloperActivitySummaryDto>? team)
    {
        _team = team;
        ShowPeople();
    }

    private List<DeveloperActivitySummaryDto> OnlineIn(Guid projectId)
        => _projects.TryGetValue(projectId, out var project)
            ? (_team ?? []).FindAll(d => d.Status == ActivityStatus.Active && string.Equals(d.RepositoryName, project.RepositoryName, StringComparison.OrdinalIgnoreCase))
            : [];

    private bool IsMe(string email) => string.Equals(email, _myEmail, StringComparison.OrdinalIgnoreCase);

    private void ShowPeople()
    {
        foreach (var card in _places.Items.Cast<CardItem>())
        {
            if (card.Value is not Place { PlanItemId: null } place || !_projects.TryGetValue(place.ProjectId, out var project))
                continue;
            var members = $"{project.MemberCount} {(project.MemberCount == 1 ? "member" : "members")}";
            card.Subtitle = OnlineIn(project.Id).Count is > 0 and var count ? $"{count} online · {members}" : members;
        }
        _places.Invalidate();
        _detail.Text = (_places.SelectedItem as CardItem)?.Subtitle;

        var online = Current is { } current ? OnlineIn(current.ProjectId) : [];
        var conflicts = ConflictDetector.Detect(online).FindAll(c => _myEmail is not null && c.Involves(_myEmail));
        var cards = online
            .OrderByDescending(d => IsMe(d.DeveloperEmail))
            .ThenBy(d => d.DeveloperName ?? d.DeveloperEmail, StringComparer.CurrentCultureIgnoreCase)
            .Select(d =>
            {
                var shared = IsMe(d.DeveloperEmail) ? [] : conflicts.FindAll(c => c.Involves(d.DeveloperEmail)).ConvertAll(c => Path.GetFileName(c.File));
                return new CardItem(
                    IsMe(d.DeveloperEmail) ? "You" : d.DeveloperName ?? d.DeveloperEmail,
                    shared.Count > 0 ? $"Same file as you: {string.Join(", ", shared)}" : TeamDigest.WorkOf(d),
                    d.DeveloperEmail,
                    shared.Count > 0 ? "Conflict" : null,
                    Alert: true,
                    Online: true);
            })
            .ToList();

        _online.Text = $"ONLINE · {cards.Count}";
        if (cards.Count > 0)
        {
            _offlineTimer.Stop();
            _onlineButton.Text = $"{cards.Count}";
            _onlineButton.ForeColor = Theme.Success;
        }
        else if (_people.Items.Count > 0)
        {
            ShowOffline(); // The last person just left.
        }
        // Unchanged cards stay, so the list does not flicker or scroll on every refresh.
        if (cards.SequenceEqual(_people.Items.Cast<CardItem>()))
            return;
        _people.BeginUpdate();
        _people.Items.Clear();
        _people.Items.AddRange([.. cards]);
        _people.EndUpdate();
        ShowSides();
    }

    /// <summary>Says for a few seconds that nobody is online; then only the gray icon stays.</summary>
    private void ShowOffline()
    {
        _onlineButton.Text = "Offline";
        _onlineButton.ForeColor = Theme.Muted;
        _offlineTimer.Stop();
        _offlineTimer.Start();
    }

    /// <summary>Shows how many new messages each place has.</summary>
    /// <param name="opened">The person sees the current place now, so its messages are not new anymore.</param>
    public void ShowUnread(bool opened = false)
    {
        if (opened && Current is { } current)
            _unread.Remove((current.ProjectId, current.PlanItemId));
        foreach (var card in _places.Items.Cast<CardItem>())
        {
            var place = (Place)card.Value;
            card.Badge = _unread.TryGetValue((place.ProjectId, place.PlanItemId), out var count) ? count > 99 ? "99+" : $"{count}" : null;
        }
        _places.Invalidate();
    }

    /// <summary>True when the person is looking at the place where this message was written.</summary>
    public bool IsReading(ProjectMessageDto message)
        => ContainsFocus && Current?.Has(message) == true;

    /// <summary>Opens the place where the message was written.</summary>
    public void GoTo(ProjectMessageDto message)
    {
        var card = _places.Items.Cast<CardItem>().FirstOrDefault(c => ((Place)c.Value).Has(message));
        if (card is null)
        {
            var place = new Place(message.ProjectId, message.PlanItemId);
            card = message.PlanItemTitle is null
                ? new CardItem(message.ProjectName, "Team chat", place, Alert: true)
                : new CardItem(message.PlanItemTitle, $"Task notes · {message.ProjectName}", place, Alert: true);
            _places.Items.Add(card);
        }
        _places.SelectedItem = card;
    }

    public async Task ReloadAsync()
    {
        if (Current is not { } place)
        {
            // Choosing the first place loads its messages.
            await LoadPlacesAsync();
            return;
        }

        await RunAsync("Could not load the messages.", async () =>
        {
            var messages = await _api.GetMessagesAsync(place.ProjectId, place.PlanItemId, _closed.Token);
            // Another place was chosen meanwhile, or nothing is new: keep what is on screen and where it is scrolled.
            if (place != Current || (_shown is not null && _shown.SequenceEqual(messages.Select(m => m.Id))))
                return;

            _shown = [.. messages.Select(m => m.Id)];
            _messages.Clear();
            if (messages.Count == 0)
                Append("No messages yet. Write the first one.", Font, Theme.Muted);
            var before = (Author: string.Empty, SentAt: DateTime.MinValue);
            foreach (var message in messages)
            {
                var sentAt = DateTime.SpecifyKind(message.CreatedAtUtc, DateTimeKind.Utc).ToLocalTime();
                var isNewDay = sentAt.Date != before.SentAt.Date;
                if (isNewDay)
                    Append($"{(before.Author.Length > 0 ? "\n" : "")}{sentAt:D}\n", Font, Theme.Muted, HorizontalAlignment.Center);

                // Own messages are at the right, like in other chat apps.
                var mine = IsMe(message.AuthorEmail);
                var side = mine ? HorizontalAlignment.Right : HorizontalAlignment.Left;
                // Messages that one person sent together share one name.
                if (isNewDay || message.AuthorEmail != before.Author || sentAt - before.SentAt > TimeSpan.FromMinutes(5))
                {
                    Append("\n", Font, Theme.Muted, side);
                    Append(mine ? "You" : message.AuthorName ?? message.AuthorEmail, _bold, mine ? Theme.Success : Theme.Text, side);
                    Append($"  {sentAt:t}\n", Font, Theme.Muted, side);
                }
                before = (message.AuthorEmail, sentAt);
                var end = 0;
                foreach (var mention in message.Mentions ?? [])
                {
                    Append(message.Text[end..mention.Start], Font, Theme.Text, side);
                    end = mention.Start + mention.Length;
                    Append(message.Text[mention.Start..end], _bold, Theme.Warning, side);
                }
                Append($"{message.Text[end..]}\n", Font, Theme.Text, side);
            }
            _messages.ScrollToCaret();
        });
    }

    private Task LoadPlacesAsync()
        => RunAsync("Could not load your projects.", async () =>
        {
            var projects = await _api.GetProjectsAsync(_closed.Token);
            var known = _places.Items.Cast<CardItem>().Select(c => c.Value).ToHashSet();
            foreach (var project in projects)
            {
                _projects[project.Id] = project;
                var place = new Place(project.Id, null);
                if (!known.Contains(place))
                    _places.Items.Add(new CardItem(project.Name, string.Empty, place, Alert: true));
            }

            ShowUnread();
            ShowPeople();
            if (Current is not null)
                return;
            if (_openAt is not null)
                GoTo(_openAt);
            else if (_places.Items.Count > 0)
                _places.SelectedIndex = 0;
            else
                _error.Text = "You have no project yet. Create or join one on the website.";
        });

    /// <summary>Drops the projects that the person left.</summary>
    public void RemoveOtherProjects(IReadOnlySet<Guid> projectIds)
    {
        foreach (var card in _places.Items.Cast<CardItem>().Where(c => !projectIds.Contains(((Place)c.Value).ProjectId)).ToList())
        {
            _projects.Remove(((Place)card.Value).ProjectId);
            _places.Items.Remove(card);
        }
        if (Current is null && _places.Items.Count > 0)
            _places.SelectedIndex = 0;
    }

    private async Task SendAsync()
    {
        var text = _text.Text.Trim();
        if (text.Length == 0 || !_send.Enabled || Current is not { } place)
            return;

        _send.Enabled = false;
        await RunAsync("The message was not sent. Your text is still here, so you can try again.", async () =>
        {
            await _api.PostMessageAsync(place.ProjectId, new PostMessageRequestDto(text, place.PlanItemId), _closed.Token);
            _text.Clear();
            await ReloadAsync();
        });
        if (!IsDisposed)
            _send.Enabled = true;
    }

    /// <summary>Offers the project's members and writes the chosen one into the message.</summary>
    private Task ShowMembersAsync()
        => RunAsync("Could not load the members. You can also type @ and a full name.", async () =>
        {
            if (Current is not { } place)
                return;

            var project = await _api.GetProjectAsync(place.ProjectId, _closed.Token);
            var members = project.Members.FindAll(m => string.Equals(m.Status, "Active", StringComparison.OrdinalIgnoreCase));
            var menu = new ContextMenuStrip();
            foreach (var member in members)
            {
                // A name that two members share would mention both, so those are written with their email.
                var shared = members.Count(m => string.Equals(m.DisplayName, member.DisplayName, StringComparison.OrdinalIgnoreCase)) > 1;
                var label = shared || string.IsNullOrWhiteSpace(member.DisplayName) ? member.Email : member.DisplayName.Trim();
                menu.Items.Add(label.Replace("&", "&&"), null, (_, _) =>
                {
                    var needsSpace = _text.SelectionStart > 0 && !char.IsWhiteSpace(_text.Text[_text.SelectionStart - 1]);
                    _text.SelectedText = $"{(needsSpace ? " " : "")}@{label} ";
                    _text.Focus();
                });
            }
            menu.Closed += (_, _) => BeginInvoke(menu.Dispose);
            menu.Show(_mention, new Point(0, 0), ToolStripDropDownDirection.AboveRight);
        });

    private async Task RunAsync(string failure, Func<Task> action)
    {
        try
        {
            await action();
            // Only its own error: a reload must not hide that a message was not sent.
            if (_error.Text == failure)
                _error.Text = string.Empty;
        }
        catch (Exception) when (_closed.IsCancellationRequested)
        {
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or JsonException)
        {
            _error.Text = failure;
        }
    }

    private void Append(string text, Font font, Color color, HorizontalAlignment side = HorizontalAlignment.Left)
    {
        _messages.SelectionStart = _messages.TextLength;
        _messages.SelectionAlignment = side;
        _messages.SelectionFont = font;
        _messages.SelectionColor = color;
        _messages.AppendText(text);
    }
}
