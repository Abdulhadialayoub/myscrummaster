namespace MSM.TRAY;

/// <summary>Leads a new user through the setup, one step at a time. Every step can be skipped.</summary>
internal sealed class SetupGuideForm : Form
{
    private readonly IReadOnlyList<Step> _steps;
    private readonly Label _position = new() { Name = "position", AutoSize = true, ForeColor = SystemColors.GrayText };
    private readonly Label _title = new() { Name = "title", AutoSize = true, Margin = new Padding(3, 4, 3, 8) };
    private readonly Label _body = new() { Name = "body", AutoSize = true, Dock = DockStyle.Fill };
    private readonly Button _action = new() { Name = "action", AutoSize = true, Padding = new Padding(10, 3, 10, 3), Margin = new Padding(3, 14, 3, 3) };
    private readonly Label _status = new() { Name = "status", AutoSize = true, Dock = DockStyle.Fill };
    private readonly ProgressBar _progress = new() { Style = ProgressBarStyle.Marquee, Dock = DockStyle.Fill, Height = 6, Visible = false };
    private readonly Button _skip = new() { Name = "skip", Text = "S&kip Setup", AutoSize = true };
    private readonly Button _back = new() { Name = "back", Text = "&Back", AutoSize = true };
    private readonly Button _next = new() { Name = "next", AutoSize = true };
    private int _index;

    /// <param name="Body">Read again after each action, because it can show what the action changed.</param>
    /// <param name="Action">Null when the step only explains something.</param>
    /// <param name="Blocked">Why the action cannot run yet, or null.</param>
    internal sealed record Step(
        string Title,
        Func<string> Body,
        string ActionText = "",
        Func<Task>? Action = null,
        Func<bool>? IsDone = null,
        Func<string?>? Blocked = null);

    public SetupGuideForm(IReadOnlyList<Step> steps)
    {
        _steps = steps;
        // The first step that still has something to do.
        _index = Math.Max(0, steps.ToList().FindIndex(s => s.IsDone?.Invoke() != true));

        Text = "Set up MyScrumMaster";
        Icon = Icon.ExtractAssociatedIcon(Environment.ProcessPath!);
        AutoScaleMode = AutoScaleMode.Dpi;
        Font = new Font("Segoe UI", 9.75f);
        _title.Font = new Font("Segoe UI Semibold", 14f);
        ClientSize = new Size(500, 370);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;

        var right = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Right, FlowDirection = FlowDirection.RightToLeft, WrapContents = false, Margin = Padding.Empty };
        right.Controls.AddRange([_next, _back]);
        var buttons = new TableLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, ColumnCount = 2, Margin = Padding.Empty };
        buttons.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        buttons.Controls.Add(_skip, 0, 0);
        buttons.Controls.Add(right, 1, 0);

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 8, Padding = new Padding(20, 16, 20, 14) };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (var row = 0; row < 8; row++)
            layout.RowStyles.Add(row == 6 ? new RowStyle(SizeType.Percent, 100) : new RowStyle(SizeType.AutoSize));
        layout.Controls.Add(_position, 0, 0);
        layout.Controls.Add(_title, 0, 1);
        layout.Controls.Add(_body, 0, 2);
        layout.Controls.Add(_action, 0, 3);
        layout.Controls.Add(_status, 0, 4);
        layout.Controls.Add(_progress, 0, 5);
        layout.Controls.Add(buttons, 0, 7);
        Controls.Add(layout);

        _action.Click += async (_, _) => await RunActionAsync();
        _skip.Click += (_, _) => Close();
        _back.Click += (_, _) => GoTo(_index - 1);
        _next.Click += (_, _) => GoTo(_index + 1);
        CancelButton = _skip;
        GoTo(_index);
    }

    private void GoTo(int index)
    {
        if (index == _steps.Count)
        {
            Close();
            return;
        }

        _index = index;
        ShowStep();
    }

    private void ShowStep()
    {
        var step = _steps[_index];
        var done = step.IsDone?.Invoke() == true;
        var blocked = done ? null : step.Blocked?.Invoke();
        var isLast = _index == _steps.Count - 1;

        _position.Text = $"Step {_index + 1} of {_steps.Count}";
        _title.Text = step.Title;
        _body.Text = step.Body();
        _action.Text = step.ActionText;
        _action.Visible = step.Action is not null;
        _action.Enabled = blocked is null;
        _status.Text = done ? "✓ Done" : blocked;
        _status.ForeColor = done ? Color.SeaGreen : SystemColors.GrayText;
        _back.Enabled = _index > 0;
        _skip.Visible = !isLast;
        _next.Text = isLast ? "&Finish" : step.Action is null || done ? "&Next" : "Skip This &Step";
        AcceptButton = step.Action is not null && _action.Enabled && !done ? _action : _next;
        ActiveControl = (Button)AcceptButton;
    }

    private async Task RunActionAsync()
    {
        SetBusy(true);
        try
        {
            await _steps[_index].Action!();
        }
        finally
        {
            if (!IsDisposed)
            {
                SetBusy(false);
                ShowStep();
            }
        }
    }

    private void SetBusy(bool busy)
    {
        _progress.Visible = busy;
        _action.Enabled = _next.Enabled = _back.Enabled = !busy;
    }
}
