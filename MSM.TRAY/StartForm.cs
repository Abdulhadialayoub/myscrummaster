using System.Drawing.Drawing2D;

namespace MSM.TRAY;

/// <summary>Small window above the clock while the app starts: the logo draws itself, then the window says whether the server answered and closes.</summary>
internal sealed class StartForm : Form
{
    private const float DrawSeconds = 0.6f;
    private const float FadeSeconds = 0.3f;
    private const float ResultSeconds = 2.5f;
    // The same shapes as the website's logo, in a 24 x 24 box.
    private static readonly PointF[] LeftBranch = [new(4.5f, 19), new(4.5f, 6.5f), new(9, 11.5f)];
    private static readonly PointF[] RightBranch = [new(19.5f, 19), new(19.5f, 6.5f), new(15, 11.5f)];

    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 15 };
    private readonly System.Diagnostics.Stopwatch _clock = System.Diagnostics.Stopwatch.StartNew();
    // Off when the user turned animations off in Windows.
    private readonly bool _animate = SystemInformation.UIEffectsEnabled;
    private readonly Font _titleFont = new("Segoe UI Semibold", 11f);
    private string _status = "Connecting to your server...";
    private Color _accent = Color.FromArgb(52, 211, 153);
    private float? _resultAt;

    public StartForm()
    {
        AutoScaleMode = AutoScaleMode.Dpi;
        Font = new Font("Segoe UI", 9f);
        BackColor = Color.FromArgb(17, 17, 19);
        ForeColor = Color.FromArgb(244, 244, 245);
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
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var border = new Pen(Color.FromArgb(63, 63, 70)))
            g.DrawRectangle(border, 0, 0, Width - 1, Height - 1);

        var drawn = _animate ? Math.Min(1, Seconds / DrawSeconds) : 1;
        var size = LogicalToDeviceUnits(52);
        var state = g.Save();
        g.TranslateTransform(LogicalToDeviceUnits(18), (Height - size) / 2f);
        g.ScaleTransform(size / 24f, size / 24f);
        using (var pen = new Pen(ForeColor, 2.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
        {
            DrawPart(g, pen, LeftBranch, drawn);
            DrawPart(g, pen, RightBranch, drawn);
        }
        if (drawn >= 1)
        {
            if (_animate && _resultAt is null)
            {
                var pulse = (Seconds - DrawSeconds) % 1.4f / 1.4f;
                FillCircle(g, Color.FromArgb((int)(130 * (1 - pulse)), _accent), 2.5f + 6 * pulse);
            }
            FillCircle(g, _accent, 2.5f);
        }
        g.Restore(state);

        var left = LogicalToDeviceUnits(88);
        var width = Width - left - LogicalToDeviceUnits(14);
        var middle = Height / 2;
        TextRenderer.DrawText(g, "MyScrumMaster", _titleFont, new Rectangle(left, middle - _titleFont.Height, width, _titleFont.Height), ForeColor, TextFormatFlags.NoPadding);
        TextRenderer.DrawText(g, _status, Font, new Rectangle(left, middle + LogicalToDeviceUnits(3), width, Font.Height), Color.FromArgb(161, 161, 170), TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
    }

    private static void FillCircle(Graphics g, Color color, float radius)
    {
        using var brush = new SolidBrush(color);
        g.FillEllipse(brush, 12 - radius, 16 - radius, radius * 2, radius * 2);
    }

    /// <summary>Draws the first part of a line, from 0 (nothing) to 1 (all of it).</summary>
    private static void DrawPart(Graphics g, Pen pen, PointF[] points, float part)
    {
        var lengths = points.Skip(1).Select((point, i) => MathF.Sqrt(MathF.Pow(point.X - points[i].X, 2) + MathF.Pow(point.Y - points[i].Y, 2))).ToArray();
        var left = lengths.Sum() * part;
        var drawn = new List<PointF> { points[0] };
        for (var i = 0; i < lengths.Length && left > 0; i++)
        {
            var share = Math.Min(1, left / lengths[i]);
            drawn.Add(new(points[i].X + (points[i + 1].X - points[i].X) * share, points[i].Y + (points[i + 1].Y - points[i].Y) * share));
            left -= lengths[i];
        }
        if (drawn.Count > 1)
            g.DrawLines(pen, drawn.ToArray());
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
