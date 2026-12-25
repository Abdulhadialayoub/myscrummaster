namespace MSM.TRAY;

/// <summary>Small window above the clock while the app starts: the logo draws itself, then the window says whether the server answered and closes.</summary>
internal sealed class StartForm : Form
{
    private const float DrawSeconds = 0.6f;
    private const float FadeSeconds = 0.3f;
    private const float ResultSeconds = 2.5f;

    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 15 };
    private readonly System.Diagnostics.Stopwatch _clock = System.Diagnostics.Stopwatch.StartNew();
    // Off when the user turned animations off in Windows.
    private readonly bool _animate = SystemInformation.UIEffectsEnabled;
    private readonly Font _titleFont = new("Segoe UI Semibold", 11f);
    private string _status = "Connecting to your server...";
    private Color _accent = Theme.Success;
    private float? _resultAt;

    public StartForm()
    {
        AutoScaleMode = AutoScaleMode.Dpi;
        Font = new Font("Segoe UI", 9f);
        BackColor = Theme.Surface;
        ForeColor = Theme.Text;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        DoubleBuffered = true;
        StartPosition = FormStartPosition.Manual;
        ClientSize = new Size(LogicalToDeviceUnits(330), LogicalToDeviceUnits(92));
        var area = Screen.PrimaryScreen!.WorkingArea;
        Location = new Point(area.Right - Width - LogicalToDeviceUnits(16), area.Bottom - Height - LogicalToDeviceUnits(16));
        AccessibleRole = AccessibleRole.Alert;
        AccessibleName = $"MyScrumMaster. {_status}";

        Click += (_, _) => Close();
        _timer.Tick += (_, _) => Advance();
        _timer.Start();
    }

    // The user may be typing somewhere else.
    protected override bool ShowWithoutActivation => true;

    private float Seconds => (float)_clock.Elapsed.TotalSeconds;

    public void ShowResult(string status, Color accent)
    {
        _status = status;
        _accent = accent;
        // The logo finishes first when the server answers at once.
        _resultAt ??= Math.Max(Seconds, DrawSeconds);
        AccessibleName = $"MyScrumMaster. {status}";
        AccessibilityNotifyClients(AccessibleEvents.NameChange, -1);
        Invalidate();
    }

    private void Advance()
    {
        var closing = _resultAt is { } at ? Seconds - at - ResultSeconds : 0;
        if (closing >= FadeSeconds || (closing > 0 && !_animate))
        {
            Close();
            return;
        }

        if (closing > 0)
            Opacity = 1 - closing / FadeSeconds;
        if (_animate)
            Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        using (var border = new Pen(Theme.Border))
            g.DrawRectangle(border, 0, 0, Width - 1, Height - 1);

        var drawn = _animate ? Math.Min(1, Seconds / DrawSeconds) : 1;
        var size = LogicalToDeviceUnits(52);
        float? pulse = _animate && _resultAt is null ? (Seconds - DrawSeconds) % 1.4f / 1.4f : null;
        Theme.DrawLogo(g, LogicalToDeviceUnits(18), (Height - size) / 2f, size, _accent, drawn, pulse);

        var left = LogicalToDeviceUnits(88);
        var width = Width - left - LogicalToDeviceUnits(14);
        var middle = Height / 2;
        TextRenderer.DrawText(g, "MyScrumMaster", _titleFont, new Rectangle(left, middle - _titleFont.Height, width, _titleFont.Height), ForeColor, TextFormatFlags.NoPadding);
        TextRenderer.DrawText(g, _status, Font, new Rectangle(left, middle + LogicalToDeviceUnits(3), width, Font.Height), Theme.Muted, TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _timer.Dispose();
            _titleFont.Dispose();
        }
        base.Dispose(disposing);
    }
}
