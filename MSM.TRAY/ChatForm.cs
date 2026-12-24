using System.Text.Json;
using MSM.CLI.Abstract;
using MSM.COMMON.Dtos;

namespace MSM.TRAY;

/// <summary>A small window for the team chat of each project, and for the notes of a task that a notification opened.</summary>
internal sealed class ChatForm : Form
{
    /// <summary>The server accepts messages up to this length.</summary>
    private const int MaxMessageLength = 2000;

    private readonly IMsmApiClient _api;
    private readonly string? _myEmail;
    private readonly ComboBox _place = new() { Name = "place", AccessibleName = "Chat", Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly RichTextBox _messages = new()
    {
        Name = "messages",
        AccessibleName = "Messages",
        Dock = DockStyle.Fill,
        ReadOnly = true,
        DetectUrls = false,
        BorderStyle = BorderStyle.None,
        BackColor = SystemColors.Window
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
        ScrollBars = ScrollBars.Vertical
    };
    private readonly Label _error = new() { Name = "error", AutoSize = true, Dock = DockStyle.Fill, ForeColor = Color.Firebrick };
    private readonly Button _send = new() { Name = "send", Text = "&Send", AutoSize = true };
    private readonly Button _mention = new() { Name = "mention", Text = "@", AccessibleName = "Mention a member", AutoSize = true };
    private readonly CancellationTokenSource _closed = new();
    private readonly Font _bold;
    private readonly ProjectMessageDto? _openAt;
    private List<Guid>? _shown;

    /// <summary>PlanItemId is null for the project's team chat.</summary>
    private sealed record Place(Guid ProjectId, Guid? PlanItemId, string Name)
    {
        public bool Has(ProjectMessageDto message) => message.ProjectId == ProjectId && message.PlanItemId == PlanItemId;

        public override string ToString() => Name;
    }

    /// <param name="openAt">Opens where this message was written; without it, the first project's chat.</param>
    public ChatForm(IMsmApiClient api, string? myEmail, ProjectMessageDto? openAt)
    {
        _api = api;
        _myEmail = myEmail;
        _openAt = openAt;

        Text = "MyScrumMaster Chat";
        Icon = Icon.ExtractAssociatedIcon(Environment.ProcessPath!);
        AutoScaleMode = AutoScaleMode.Dpi;
        Font = new Font("Segoe UI", 9.75f);
        _bold = new Font(Font, FontStyle.Bold);
        ClientSize = new Size(360, 460);
        MinimumSize = new Size(280, 320);
        MaximizeBox = false;
        StartPosition = FormStartPosition.Manual;
        KeyPreview = true;

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5, Padding = new Padding(10) };
        // Keeps long texts inside the window; the label wraps instead.
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        var buttons = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, Margin = Padding.Empty };
        buttons.Controls.AddRange([_send, _mention]);
        layout.Controls.AddRange([_place, _messages, _error, _text, buttons]);
        Controls.Add(layout);

        _place.SelectedIndexChanged += async (_, _) =>
        {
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
        KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Escape)
                Close();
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
        => ContainsFocus && _place.SelectedItem is Place place && place.Has(message);

    /// <summary>Opens the place where the message was written.</summary>
    public void GoTo(ProjectMessageDto message)
    {
        var place = _place.Items.Cast<Place>().FirstOrDefault(p => p.Has(message));
        if (place is null)
        {
            place = new Place(message.ProjectId, message.PlanItemId, message.PlanItemTitle is null ? message.ProjectName : $"{message.ProjectName}: {message.PlanItemTitle}");
            _place.Items.Add(place);
        }
        _place.SelectedItem = place;
    }

    public async Task ReloadAsync()
    {
        if (_place.SelectedItem is not Place place)
        {
            // Choosing the first place loads its messages.
            await LoadPlacesAsync();
            return;
        }

        await RunAsync("Could not load the messages.", async () =>
        {
            var messages = await _api.GetMessagesAsync(place.ProjectId, place.PlanItemId, _closed.Token);
            // Another place was chosen meanwhile, or nothing is new: keep what is on screen and where it is scrolled.
            if (!Equals(place, _place.SelectedItem) || (_shown is not null && _shown.SequenceEqual(messages.Select(m => m.Id))))
                return;

            _shown = [.. messages.Select(m => m.Id)];
            _messages.Clear();
            if (messages.Count == 0)
                Append("No messages yet.", Font, SystemColors.GrayText);
            foreach (var message in messages)
            {
                var mine = string.Equals(message.AuthorEmail, _myEmail, StringComparison.OrdinalIgnoreCase);
                Append(mine ? "You" : message.AuthorName ?? message.AuthorEmail, _bold, SystemColors.WindowText);
                Append($"  {DateTime.SpecifyKind(message.CreatedAtUtc, DateTimeKind.Utc).ToLocalTime():g}\n", Font, SystemColors.GrayText);
                var end = 0;
                foreach (var mention in message.Mentions ?? [])
                {
                    Append(message.Text[end..mention.Start], Font, SystemColors.WindowText);
                    end = mention.Start + mention.Length;
                    Append(message.Text[mention.Start..end], _bold, SystemColors.HotTrack);
                }
                Append($"{message.Text[end..]}\n\n", Font, SystemColors.WindowText);
            }
            _messages.ScrollToCaret();
        });
    }

    private Task LoadPlacesAsync()
        => RunAsync("Could not load your projects.", async () =>
        {
            var projects = await _api.GetProjectsAsync(_closed.Token);
            foreach (var place in projects.Select(p => new Place(p.Id, null, p.Name)).Where(p => !_place.Items.Contains(p)))
                _place.Items.Add(place);

            if (_place.SelectedItem is not null)
                return;
            if (_openAt is not null)
                GoTo(_openAt);
            else if (_place.Items.Count > 0)
                _place.SelectedIndex = 0;
            else
                _error.Text = "You have no project yet. Create or join one on the website.";
        });

    private async Task SendAsync()
    {
        var text = _text.Text.Trim();
        if (text.Length == 0 || !_send.Enabled || _place.SelectedItem is not Place place)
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
            if (_place.SelectedItem is not Place place)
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

    private void Append(string text, Font font, Color color)
    {
        _messages.SelectionStart = _messages.TextLength;
        _messages.SelectionFont = font;
        _messages.SelectionColor = color;
        _messages.AppendText(text);
    }
}
