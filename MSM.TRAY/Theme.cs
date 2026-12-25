using System.Drawing.Drawing2D;

namespace MSM.TRAY;

/// <summary>The colors and the logo of the website, for every window of the tray app.</summary>
internal static class Theme
{
    public static readonly Color Canvas = Color.FromArgb(9, 9, 11);
    public static readonly Color Surface = Color.FromArgb(17, 17, 19);
    public static readonly Color Selected = Color.FromArgb(39, 39, 42);
    public static readonly Color Border = Color.FromArgb(63, 63, 70);
    public static readonly Color Text = Color.FromArgb(244, 244, 245);
    public static readonly Color Muted = Color.FromArgb(161, 161, 170);
    public static readonly Color Success = Color.FromArgb(52, 211, 153);
    public static readonly Color Warning = Color.FromArgb(251, 191, 36);
    public static readonly Color Danger = Color.FromArgb(248, 113, 113);

    // The same shapes as the website's logo, in a 24 x 24 box.
    private static readonly PointF[] LeftBranch = [new(4.5f, 19), new(4.5f, 6.5f), new(9, 11.5f)];
    private static readonly PointF[] RightBranch = [new(19.5f, 19), new(19.5f, 6.5f), new(15, 11.5f)];

    /// <param name="drawn">How much of the branches is visible, from 0 to 1. The hub appears when they are complete.</param>
    /// <param name="pulse">Position of the ring around the hub, from 0 to 1, or null for no ring.</param>
    public static void DrawLogo(Graphics g, float x, float y, float size, Color hub, float drawn = 1, float? pulse = null)
    {
        var state = g.Save();
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TranslateTransform(x, y);
        g.ScaleTransform(size / 24f, size / 24f);
        using (var pen = new Pen(Text, 2.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
        {
            DrawPart(g, pen, LeftBranch, drawn);
            DrawPart(g, pen, RightBranch, drawn);
        }
        if (drawn >= 1)
        {
            if (pulse is { } at)
                FillCircle(g, Color.FromArgb((int)(130 * (1 - at)), hub), 2.5f + 6 * at);
            FillCircle(g, hub, 2.5f);
        }
        g.Restore(state);
    }

    public static Bitmap CreateLogo(int size, Color hub)
    {
        var bitmap = new Bitmap(size, size);
        using var g = Graphics.FromImage(bitmap);
        DrawLogo(g, 0, 0, size, hub);
        return bitmap;
    }

    /// <summary>Centers the visible shape of a short text. Windows centers the line box, which leaves numbers off center in a circle.</summary>
    public static void DrawCentered(Graphics g, string text, Font font, Color color, RectangleF bounds)
    {
        using var path = new GraphicsPath();
        path.AddString(text, font.FontFamily, (int)font.Style, font.SizeInPoints * g.DpiY / 72, PointF.Empty, StringFormat.GenericTypographic);
        var shape = path.GetBounds();
        using var move = new Matrix();
        move.Translate(bounds.X + (bounds.Width - shape.Width) / 2 - shape.X, bounds.Y + (bounds.Height - shape.Height) / 2 - shape.Y);
        path.Transform(move);
        using var brush = new SolidBrush(color);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.FillPath(brush, path);
    }

    /// <summary>An icon from the icon font of Windows 10 and 11.</summary>
    public static Bitmap CreateIcon(string glyph, int size)
    {
        var bitmap = new Bitmap(size, size);
        using var g = Graphics.FromImage(bitmap);
        using var font = new Font("Segoe MDL2 Assets", size * 72f / g.DpiY);
        DrawCentered(g, glyph, font, Text, new RectangleF(0, 0, size, size));
        return bitmap;
    }

    /// <summary>A check mark inside these bounds.</summary>
    public static void DrawCheck(Graphics g, Color color, RectangleF bounds)
    {
        using var pen = new Pen(color, bounds.Width / 10f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
        PointF At(float x, float y) => new(bounds.Left + bounds.Width * x, bounds.Top + bounds.Height * y);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.DrawLines(pen, [At(0.28f, 0.52f), At(0.44f, 0.68f), At(0.73f, 0.35f)]);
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
}

/// <summary>A dark window with the app's icon and font. Escape closes it.</summary>
internal abstract class ThemedForm : Form
{
    protected ThemedForm(string title)
    {
        Text = title;
        Icon = Icon.ExtractAssociatedIcon(Environment.ProcessPath!);
        AutoScaleMode = AutoScaleMode.Dpi;
        Font = new Font("Segoe UI", 9.75f);
        BackColor = Theme.Canvas;
        ForeColor = Theme.Text;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        KeyPreview = true;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode == Keys.Escape && !e.Handled)
            Close();
    }

    protected static Label CreateTitle(string text = "")
        => new() { Name = "title", Text = text, AutoSize = true, Font = new Font("Segoe UI Semibold", 14f), Margin = new Padding(1, 0, 3, 6) };

    /// <summary>One column where every row takes the height it needs, except one that fills the rest.</summary>
    protected static TableLayoutPanel CreateColumn(int fillRow, params Control[] rows)
    {
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = rows.Length, Padding = new Padding(20, 16, 20, 14) };
        // Keeps long texts inside the window; the label wraps instead.
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (var row = 0; row < rows.Length; row++)
        {
            layout.RowStyles.Add(row == fillRow ? new RowStyle(SizeType.Percent, 100) : new RowStyle(SizeType.AutoSize));
            layout.Controls.Add(rows[row], 0, row);
        }
        return layout;
    }

    /// <summary>Buttons at the right edge; the first one is the rightmost. Tab still goes from left to right.</summary>
    protected static FlowLayoutPanel CreateButtons(params Control[] buttons)
    {
        var panel = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, WrapContents = false, Margin = new Padding(0, 10, 0, 0) };
        panel.Controls.AddRange(buttons);
        for (var i = 0; i < buttons.Length; i++)
            buttons[i].TabIndex = buttons.Length - i;
        return panel;
    }
}

internal sealed class ThemedButton : Button
{
    private bool _primary;

    public ThemedButton(string name, string text, bool primary = false)
    {
        Name = name;
        Text = text;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Padding = new Padding(8, 3, 8, 3);
        FlatStyle = FlatStyle.Flat;
        SetPrimary(primary);
    }

    public void SetPrimary(bool primary)
    {
        _primary = primary;
        ApplyColors();
    }

    protected override void OnEnabledChanged(EventArgs e)
    {
        base.OnEnabledChanged(e);
        ApplyColors();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (Enabled)
            return;

        // Windows draws disabled text almost black, which cannot be read here.
        var inside = Rectangle.Inflate(ClientRectangle, -3, -3);
        using var background = new SolidBrush(BackColor);
        e.Graphics.FillRectangle(background, inside);
        TextRenderer.DrawText(e.Graphics, Text, Font, inside, Color.FromArgb(113, 113, 122), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.HidePrefix);
    }

    private void ApplyColors()
    {
        var bright = _primary && Enabled;
        BackColor = bright ? Theme.Text : Theme.Surface;
        ForeColor = bright ? Theme.Canvas : Theme.Text;
        FlatAppearance.BorderColor = bright ? Theme.Text : Theme.Border;
        FlatAppearance.MouseOverBackColor = bright ? Color.White : Theme.Selected;
        FlatAppearance.MouseDownBackColor = bright ? Theme.Muted : Theme.Border;
    }
}
