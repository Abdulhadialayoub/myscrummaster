namespace MSM.TRAY;

/// <summary>Small window above the clock that follows an update from "found" to "finished". Closing it stops a running download.</summary>
internal sealed class UpdateForm : ThemedForm
{
    private const int TextWidth = 290;

    private readonly PictureBox _logo = new() { SizeMode = PictureBoxSizeMode.AutoSize, Margin = new Padding(0, 2, 14, 0) };
    private readonly Label _title = new() { Name = "title", AutoSize = true, Font = new Font("Segoe UI Semibold", 11f), Margin = new Padding(0, 0, 0, 4), UseMnemonic = false };
    private readonly Label _text = new() { Name = "text", AutoSize = true, ForeColor = Theme.Muted, UseMnemonic = false, Margin = new Padding(0) };
    private readonly Panel _bar = new() { Name = "bar", AccessibleName = "Download", AccessibleRole = AccessibleRole.ProgressBar, Dock = DockStyle.Fill, Height = 6, Margin = new Padding(0, 14, 0, 2), BackColor = Theme.Selected };
    private readonly Panel _done = new() { BackColor = Theme.Success, Location = Point.Empty };
    private readonly TableLayoutPanel _layout = new() { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 2, Margin = Padding.Empty, Padding = new Padding(18, 16, 18, 14) };
    private FlowLayoutPanel? _buttons;

    public UpdateForm() : base("MyScrumMaster Update")
    {
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        BackColor = Theme.Surface;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        AccessibleRole = AccessibleRole.Alert;

        _text.MinimumSize = new Size(TextWidth, 0);
        _text.MaximumSize = new Size(TextWidth, 0);
        _bar.Controls.Add(_done);
        _layout.Controls.Add(_logo, 0, 0);
        _layout.SetRowSpan(_logo, 2);
        _layout.Controls.Add(_title, 1, 0);
        _layout.Controls.Add(_text, 1, 1);
        _layout.Controls.Add(_bar, 0, 2);
        _layout.SetColumnSpan(_bar, 2);
        Controls.Add(_layout);

        _layout.Paint += (_, e) =>
        {
            using var border = new Pen(Theme.Border);
            e.Graphics.DrawRectangle(border, 0, 0, _layout.Width - 1, _layout.Height - 1);
        };
        Disposed += (_, _) => _logo.Image?.Dispose();
    }

    // The user may be typing somewhere else.
    protected override bool ShowWithoutActivation => true;

    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        var area = Screen.PrimaryScreen!.WorkingArea;
        Location = new Point(area.Right - Width - LogicalToDeviceUnits(16), area.Bottom - Height - LogicalToDeviceUnits(16));
    }

    /// <summary>Fills the window and opens it when it is not open yet.</summary>
    /// <param name="actions">Buttons from right to left. The first one is the main one.</param>
    public void ShowStep(string title, string text, Color accent, params (string Text, Action OnClick)[] actions)
    {
        SuspendLayout();
        var logo = _logo.Image;
        _logo.Image = Theme.CreateLogo(LogicalToDeviceUnits(40), accent);
        logo?.Dispose();
        _title.Text = title;
        _text.Text = text;
        _bar.Visible = false;

        _buttons?.Dispose();
        _buttons = CreateButtons([.. actions.Select((action, i) =>
        {
            var button = new ThemedButton($"action{i}", action.Text, primary: i == 0 && actions.Length > 1);
            button.Click += (_, _) => action.OnClick();
            return button;
        })]);
        _layout.Controls.Add(_buttons, 0, 3);
        _layout.SetColumnSpan(_buttons, 2);
        ResumeLayout(true);
        Show();

        AccessibleName = $"{title}. {text}";
        AccessibilityNotifyClients(AccessibleEvents.NameChange, -1);
    }

    /// <param name="part">From 0 to 1.</param>
    public void ShowProgress(double part)
    {
        _bar.Visible = true;
        _done.Size = new Size((int)(_bar.Width * part), _bar.Height);
        _bar.AccessibleDescription = _text.Text = part < 1 ? $"{part:P0} downloaded. The app restarts by itself." : "Installing. The app restarts by itself.";
    }
}
