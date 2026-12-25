namespace MSM.TRAY;

/// <summary>Leads a new user through the setup, one step at a time. Every step can be skipped.</summary>
internal sealed class SetupGuideForm : ThemedForm
{
    private readonly IReadOnlyList<Step> _steps;
    private readonly Label _position = new() { Name = "position", AutoSize = true, ForeColor = Theme.Muted };
    private readonly Label _title = CreateTitle();
    private readonly Label _body = new() { Name = "body", AutoSize = true, Dock = DockStyle.Fill };
    private readonly ThemedButton _action = new("action", "", primary: true) { Margin = new Padding(3, 14, 3, 6) };
    private readonly Label _status = new() { Name = "status", AutoSize = true, Dock = DockStyle.Fill };
    private readonly ProgressBar _progress = new() { Style = ProgressBarStyle.Marquee, Dock = DockStyle.Fill, Height = 6, Visible = false };
    private readonly ThemedButton _skip = new("skip", "S&kip Setup");
    private readonly ThemedButton _back = new("back", "&Back");
    private readonly ThemedButton _next = new("next", "");
    private readonly Panel _rail = new() { Dock = DockStyle.Left, Width = 200, BackColor = Theme.Surface };
    private readonly Font _bold;
    private bool[] _done = [];
    private bool _busy;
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

    public SetupGuideForm(IReadOnlyList<Step> steps) : base("Set up MyScrumMaster")
    {
        _steps = steps;
        // The first step that still has something to do.
        _index = Math.Max(0, steps.ToList().FindIndex(s => s.IsDone?.Invoke() != true));

        _bold = new Font("Segoe UI Semibold", Font.Size);
        ClientSize = new Size(700, 430);
        FormBorderStyle = FormBorderStyle.FixedDialog;

        var right = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Right, FlowDirection = FlowDirection.RightToLeft, WrapContents = false, Margin = Padding.Empty };
        right.Controls.AddRange([_next, _back]);
        var buttons = new TableLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, ColumnCount = 2, Margin = Padding.Empty };
        buttons.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        buttons.Controls.Add(_skip, 0, 0);
        buttons.Controls.Add(right, 1, 0);

        var space = new Panel { Margin = Padding.Empty, Size = Size.Empty };
        Controls.Add(CreateColumn(6, _position, _title, _body, _action, _status, _progress, space, buttons));
        Controls.Add(_rail);

        _rail.Paint += (_, e) => PaintRail(e.Graphics);
        Disposed += (_, _) => _bold.Dispose();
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

    /// <summary>Shows what changed outside the guide, for example a sign-out in the menu.</summary>
    public void Reload()
    {
        if (!_busy)
            ShowStep();
    }

    private void ShowStep()
    {
        var step = _steps[_index];
        _done = [.. _steps.Select(s => s.IsDone?.Invoke() == true)];
        var done = _done[_index];
        var blocked = done ? null : step.Blocked?.Invoke();
        var isLast = _index == _steps.Count - 1;

        _position.Text = $"Step {_index + 1} of {_steps.Count}";
        _title.Text = step.Title;
        _body.Text = step.Body();
        _action.Text = step.ActionText;
        _action.Visible = step.Action is not null;
        _action.Enabled = blocked is null;
        _status.Text = done ? "✓ Done" : blocked;
        _status.ForeColor = done ? Theme.Success : Theme.Muted;
        _back.Enabled = _index > 0;
        _skip.Visible = !isLast;
        _next.Text = isLast ? "&Finish" : step.Action is null || done ? "&Next" : "Skip This &Step";
        AcceptButton = step.Action is not null && _action.Enabled && !done ? _action : _next;
        _action.SetPrimary(AcceptButton == _action);
        _next.SetPrimary(AcceptButton == _next);
        ActiveControl = (Button)AcceptButton;
        _rail.Invalidate();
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
        _busy = busy;
        _progress.Visible = busy;
        _action.Enabled = _next.Enabled = _back.Enabled = !busy;
    }

    private void PaintRail(Graphics g)
    {
        var left = LogicalToDeviceUnits(18);
        var size = LogicalToDeviceUnits(36);
        Theme.DrawLogo(g, left - LogicalToDeviceUnits(4), LogicalToDeviceUnits(18), size, Theme.Success);
        var center = TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;
        TextRenderer.DrawText(g, "MyScrumMaster", _bold, new Rectangle(left + size, LogicalToDeviceUnits(18), _rail.Width - left - size, size), Theme.Text, center);

        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        var row = LogicalToDeviceUnits(38);
        var dot = LogicalToDeviceUnits(22);
        for (var i = 0; i < _steps.Count; i++)
        {
            var top = LogicalToDeviceUnits(80) + i * row;
            var circle = new Rectangle(left, top + (row - dot) / 2, dot, dot);
            var current = i == _index;
            using (var pen = new Pen(_done[i] ? Theme.Success : current ? Theme.Text : Theme.Border))
                g.DrawEllipse(pen, circle);
            if (_done[i])
                Theme.DrawCheck(g, Theme.Success, circle);
            else
                Theme.DrawCentered(g, $"{i + 1}", _bold, current ? Theme.Text : Theme.Muted, circle);
            TextRenderer.DrawText(g, _steps[i].Title, current ? _bold : Font, new Rectangle(circle.Right + LogicalToDeviceUnits(10), top, _rail.Width - circle.Right - LogicalToDeviceUnits(10), row), current ? Theme.Text : Theme.Muted, center | TextFormatFlags.EndEllipsis);
        }
    }
}
