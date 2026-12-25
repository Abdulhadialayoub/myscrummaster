using System.Text.Json;
using MSM.CLI.Abstract;
using MSM.COMMON.Dtos;

namespace MSM.TRAY;

/// <summary>A small window for the team chat of each project, and for the notes of a task that a notification opened.</summary>
internal sealed class ChatForm : ThemedForm
{
    /// <summary>The server accepts messages up to this length.</summary>
    private const int MaxMessageLength = 2000;

    private readonly IMsmApiClient _api;
    private readonly string? _myEmail;
    private readonly CardList _places = new("places", "Chats", Theme.Surface);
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
    public ChatForm(IMsmApiClient api, string? myEmail, ProjectMessageDto? openAt) : base("MyScrumMaster Chat")
    {
        _api = api;
        _myEmail = myEmail;
        _openAt = openAt;

        _bold = new Font("Segoe UI Semibold", Font.Size);
        ClientSize = new Size(660, 500);
        MinimumSize = new Size(480, 360);
        StartPosition = FormStartPosition.Manual;
        _name.UseMnemonic = false;
        var tips = new ToolTip();
        tips.SetToolTip(_mention, "Mention a member");
        Disposed += (_, _) => tips.Dispose();

        var heading = new Label { Text = "PROJECTS", AutoSize = true, ForeColor = Theme.Muted, Font = new Font("Segoe UI Semibold", 9f), Margin = new Padding(6, 0, 3, 6) };
        var side = CreateColumn(1, heading, _places);
        side.Dock = DockStyle.Left;
        side.Width = 220;
        side.BackColor = Theme.Surface;
        side.Padding = new Padding(8, 18, 8, 8);
        Controls.Add(CreateColumn(2, _name, _detail, _messages, _error, _text, CreateButtons(_send, _mention)));
        Controls.Add(side);

        _places.SelectedIndexChanged += async (_, _) =>
        {
            var card = _places.SelectedItem as CardItem;
            _name.Text = card?.Title;
            _detail.Text = card?.Subtitle;
            _shown = null;
            _messages.Clear();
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
                var mine = string.Equals(message.AuthorEmail, _myEmail, StringComparison.OrdinalIgnoreCase);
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
                var place = new Place(project.Id, null);
                if (!known.Contains(place))
                    _places.Items.Add(new CardItem(project.Name, $"Team chat · {project.MemberCount} {(project.MemberCount == 1 ? "member" : "members")}", place));
            }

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
