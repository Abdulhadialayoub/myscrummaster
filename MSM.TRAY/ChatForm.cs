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

    private readonly IMsmApiClient _api;
    private readonly string? _myEmail;
    private readonly CardList _places = new("places", "Chats", Theme.Surface);
    private readonly CardList _people = new("people", "Who is online", Theme.Surface, subtitleLines: 2);
    private readonly Label _online = CreateHeading("ONLINE");
    private readonly Label _nobody = new() { Name = "nobody", AutoSize = true, ForeColor = Theme.Muted, Margin = new Padding(6, 0, 3, 6) };
    private readonly Dictionary<Guid, ProjectSummaryDto> _projects = [];
    private List<DeveloperActivitySummaryDto>? _team;
    private readonly Label _name = CreateTitle();
    private readonly Label _detail = new() { Name = "detail", AutoSize = true, ForeColor = Theme.Muted, UseMnemonic = false, Margin = new Padding(3, 0, 3, 10) };
    private readonly RichTextBox _messages = new()
    {
        Name = "messages",
        AccessibleName = "Messages",
        Dock = DockStyle.Fill,
        ReadOnly = true,
        DetectUrls = false,
        BorderStyle = BorderStyle.None,
        BackColor = Theme.Canvas
    };
    private readonly TextBox _text = new()
    {
        Name = "text",
        AccessibleName = "Message",
        PlaceholderText = "Write a message. Enter sends it, @ mentions a member.",
        Dock = DockStyle.Fill,
        Multiline = true,
        Height = 56,
        MaxLength = MaxMessageLength,
        ScrollBars = ScrollBars.Vertical,
        BorderStyle = BorderStyle.FixedSingle,
        BackColor = Theme.Surface
    };
    private readonly Label _error = new() { Name = "error", AutoSize = true, Dock = DockStyle.Fill, ForeColor = Theme.Danger };
    private readonly ThemedButton _send = new("send", "&Send", primary: true);
    private readonly ThemedButton _mention = new("mention", "@") { AccessibleName = "Mention a member" };
    private readonly ThemedButton _projectsButton = CreateSideButton("toggleProjects");
    private readonly ThemedButton _onlineButton = CreateSideButton("toggleOnline");
    private readonly ToolTip _tips = new();
    private bool _showsProjects = true;
    private bool _showsOnline = true;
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
    /// <param name="saveSides">Remembers whether the projects and the online list are shown.</param>
    public ChatForm(IMsmApiClient api, CliConfig config, ProjectMessageDto? openAt, List<DeveloperActivitySummaryDto>? team, Action<bool, bool> saveSides) : base("MyScrumMaster Chat")
    {
        _api = api;
        _myEmail = config.DeveloperEmail;
        _openAt = openAt;
        _team = team;

        _bold = new Font("Segoe UI Semibold", Font.Size);
        ClientSize = new Size(880, 520);
        MinimumSize = new Size(720, 380);
        StartPosition = FormStartPosition.Manual;
        _name.UseMnemonic = false;
        _tips.SetToolTip(_mention, "Mention a member");
        _projectsButton.Image = Theme.CreateIcon("\uE700", LogicalToDeviceUnits(14));
        _onlineButton.Image = Theme.CreateIcon("\uE77B", LogicalToDeviceUnits(14));
        Disposed += (_, _) =>
        {
            _tips.Dispose();
            _projectsButton.Image.Dispose();
            _onlineButton.Image.Dispose();
        };

        var projects = CreateSide(DockStyle.Left, 1, CreateHeading("PROJECTS"), _places);
        var online = CreateSide(DockStyle.Right, 2, _online, _nobody, _people);
        Controls.Add(CreateColumn(2, CreateHeader(), _detail, _messages, _error, _text, CreateButtons(_send, _mention)));
        Controls.Add(projects);
        Controls.Add(online);
        NameSideButtons();

        _projectsButton.Click += (_, _) =>
        {
            ShowSide(projects, _showsProjects = !_showsProjects);
            saveSides(_showsProjects, _showsOnline);
        };
        _onlineButton.Click += (_, _) =>
        {
            ShowSide(online, _showsOnline = !_showsOnline);
            saveSides(_showsProjects, _showsOnline);
        };

        _places.SelectedIndexChanged += async (_, _) =>
        {
            _name.Text = (_places.SelectedItem as CardItem)?.Title;
            _shown = null;
            _messages.Clear();
            ShowPeople();
            await ReloadAsync();
        };
        _send.Click += async (_, _) => await SendAsync();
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
            if (!config.ChatShowsProjects)
                ShowSide(projects, _showsProjects = false);
            if (!config.ChatShowsOnline)
                ShowSide(online, _showsOnline = false);
            var corner = Screen.PrimaryScreen!.WorkingArea;
            Location = new Point(corner.Right - Width - 12, corner.Bottom - Height - 12);
            await ReloadAsync();
        };
        Shown += (_, _) => _text.Focus();
        FormClosed += (_, _) =>
        {
            _closed.Cancel();
            _bold.Dispose();
        };
    }

    private static ThemedButton CreateSideButton(string name)
        => new(name, string.Empty) { TextImageRelation = TextImageRelation.ImageBeforeText, Padding = new Padding(5, 3, 5, 3), Margin = new Padding(0), Anchor = AnchorStyles.Top | AnchorStyles.Bottom };

    private TableLayoutPanel CreateHeader()
    {
        var header = new TableLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, Margin = new Padding(0, 0, 0, 4) };
        header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        _name.Margin = new Padding(8, 0, 8, 0);
        _name.Anchor = AnchorStyles.Left;
        header.Controls.Add(_projectsButton, 0, 0);
        header.Controls.Add(_name, 1, 0);
        header.Controls.Add(_onlineButton, 2, 0);
        return header;
    }

    /// <summary>The window grows or shrinks with the side, so the chat keeps its width and its place on the screen.</summary>
    private void ShowSide(Control side, bool show)
    {
        var change = show ? side.Width : -side.Width;
        var width = Width + change;
        var left = side.Dock == DockStyle.Left ? Left - change : Left;
        if (show)
        {
            var screen = Screen.FromControl(this).WorkingArea;
            left = Math.Max(screen.Left, Math.Min(left, screen.Right - width));
        }

        SuspendLayout();
        side.Visible = show;
        MinimumSize = new Size(MinimumSize.Width + change, MinimumSize.Height);
        SetBounds(left, Top, width, Height);
        ResumeLayout();
        NameSideButtons();
    }

    private void NameSideButtons()
    {
        Set(_projectsButton, _showsProjects ? "Hide projects" : "Show projects");
        Set(_onlineButton, $"{(_showsOnline ? "Hide" : "Show")} who is online{(_onlineButton.Text.Length > 0 ? $" ({_onlineButton.Text})" : "")}");

        void Set(ThemedButton button, string name)
        {
            button.AccessibleName = name;
            _tips.SetToolTip(button, name);
        }
    }

    private static Label CreateHeading(string text)
        => new() { Text = text, AutoSize = true, ForeColor = Theme.Muted, Font = new Font("Segoe UI Semibold", 9f), Margin = new Padding(6, 0, 3, 6) };

    private static TableLayoutPanel CreateSide(DockStyle dock, int fillRow, params Control[] rows)
    {
        var side = CreateColumn(fillRow, rows);
        side.Dock = dock;
        side.Width = 230;
        side.BackColor = Theme.Surface;
        side.Padding = new Padding(8, 18, 8, 8);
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
                    Alert: true);
            })
            .ToList();

        _online.Text = _team is null ? "ONLINE" : $"ONLINE · {cards.Count}";
        _onlineButton.Text = _team is null ? string.Empty : $"{cards.Count}";
        // Someone changes the same file: visible even while the list is hidden.
        _onlineButton.ForeColor = conflicts.Count > 0 ? Theme.Danger : Theme.Text;
        NameSideButtons();
        _nobody.Text = _team is null ? "Not connected" : "Nobody is working now";
        _nobody.Visible = cards.Count == 0;
        // Unchanged cards stay, so the list does not flicker or scroll on every refresh.
        if (cards.SequenceEqual(_people.Items.Cast<CardItem>()))
            return;
        _people.BeginUpdate();
        _people.Items.Clear();
        _people.Items.AddRange([.. cards]);
        _people.EndUpdate();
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
                ? new CardItem(message.ProjectName, "Team chat", place)
                : new CardItem(message.PlanItemTitle, $"Task notes · {message.ProjectName}", place);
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
            DateTime? day = null;
            foreach (var message in messages)
            {
                var sentAt = DateTime.SpecifyKind(message.CreatedAtUtc, DateTimeKind.Utc).ToLocalTime();
                if (sentAt.Date != day)
                {
                    day = sentAt.Date;
                    Append($"{sentAt:D}\n\n", Font, Theme.Muted, HorizontalAlignment.Center);
                }

                // Own messages are at the right, like in other chat apps.
                var mine = IsMe(message.AuthorEmail);
                var side = mine ? HorizontalAlignment.Right : HorizontalAlignment.Left;
                Append(mine ? "You" : message.AuthorName ?? message.AuthorEmail, _bold, mine ? Theme.Success : Theme.Text, side);
                Append($"  {sentAt:t}\n", Font, Theme.Muted, side);
                var end = 0;
                foreach (var mention in message.Mentions ?? [])
                {
                    Append(message.Text[end..mention.Start], Font, Theme.Text, side);
                    end = mention.Start + mention.Length;
                    Append(message.Text[mention.Start..end], _bold, Theme.Warning, side);
                }
                Append($"{message.Text[end..]}\n\n", Font, Theme.Text, side);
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
                    _places.Items.Add(new CardItem(project.Name, string.Empty, place));
            }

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
