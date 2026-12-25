using System.Drawing.Drawing2D;

namespace MSM.TRAY;

/// <param name="Value">What the card stands for.</param>
internal sealed record CardItem(string Title, string Subtitle, object Value, string? Badge = null)
{
    // Screen readers read this text.
    public override string ToString() => string.Join(", ", new[] { Title, Badge, Subtitle }.Where(part => !string.IsNullOrEmpty(part)));
}

/// <summary>A dark list of cards with initials, a title, and a second line. With multiple selection, each card shows a check box.</summary>
internal sealed class CardList : ListBox
{
    private readonly Font _titleFont = new("Segoe UI Semibold", 9.75f);
    private readonly Font _smallFont = new("Segoe UI", 9f);

    public CardList(string name, string accessibleName, Color background)
    {
        Name = name;
        AccessibleName = accessibleName;
        BackColor = background;
        ForeColor = Theme.Text;
        BorderStyle = BorderStyle.None;
        Dock = DockStyle.Fill;
        DrawMode = DrawMode.OwnerDrawFixed;
        IntegralHeight = false;
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        ItemHeight = LogicalToDeviceUnits(56);
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        Invalidate();
    }

    protected override void OnDrawItem(DrawItemEventArgs e)
    {
        using (var background = new SolidBrush(BackColor))
            e.Graphics.FillRectangle(background, e.Bounds);
        if (e.Index < 0 || Items[e.Index] is not CardItem item)
            return;

        var g = e.Graphics;
        var gap = LogicalToDeviceUnits(10);
        var selected = e.State.HasFlag(DrawItemState.Selected);
        var card = Rectangle.Inflate(e.Bounds, -LogicalToDeviceUnits(4), -LogicalToDeviceUnits(2));
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var shape = RoundedRectangle(card, LogicalToDeviceUnits(8)))
        {
            if (selected)
            {
                using var fill = new SolidBrush(Theme.Selected);
                g.FillPath(fill, shape);
            }
            if (e.State.HasFlag(DrawItemState.Focus) && !e.State.HasFlag(DrawItemState.NoFocusRect))
            {
                using var focus = new Pen(Theme.Muted);
                g.DrawPath(focus, shape);
            }
        }

        var size = LogicalToDeviceUnits(SelectionMode == SelectionMode.One ? 30 : 18);
        var mark = new Rectangle(card.Left + gap, card.Top + (card.Height - size) / 2, size, size);
        if (SelectionMode == SelectionMode.One)
            DrawInitials(g, mark, item.Title);
        else
            DrawCheckBox(g, mark, selected);

        var left = mark.Right + gap;
        var right = card.Right - gap;
        if (item.Badge is not null)
        {
            var width = TextRenderer.MeasureText(g, item.Badge, _smallFont, Size.Empty, TextFormatFlags.NoPadding).Width;
            TextRenderer.DrawText(g, item.Badge, _smallFont, new Rectangle(right - width, card.Top, width, card.Height), Theme.Success, TextFormatFlags.NoPadding | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            right -= width + gap;
        }

        const TextFormatFlags Line = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
        var top = card.Top + (card.Height - _titleFont.Height - _smallFont.Height) / 2;
        TextRenderer.DrawText(g, item.Title, _titleFont, new Rectangle(left, top, right - left, _titleFont.Height), Theme.Text, Line | TextFormatFlags.EndEllipsis);
        TextRenderer.DrawText(g, item.Subtitle, _smallFont, new Rectangle(left, top + _titleFont.Height, right - left, _smallFont.Height), Theme.Muted, Line | TextFormatFlags.PathEllipsis);
    }

    private void DrawInitials(Graphics g, Rectangle bounds, string title)
    {
        var words = title.Split([' ', '-', '_', '.'], StringSplitOptions.RemoveEmptyEntries);
        var initials = string.Concat(words.Take(2).Select(word => char.ToUpperInvariant(word[0])));
        using var fill = new SolidBrush(Color.FromArgb(52, 52, 56));
        g.FillEllipse(fill, bounds);
        Theme.DrawCentered(g, initials, _smallFont, Theme.Text, bounds);
    }

    private void DrawCheckBox(Graphics g, Rectangle bounds, bool selected)
    {
        using var shape = RoundedRectangle(bounds, LogicalToDeviceUnits(4));
        using var fill = new SolidBrush(selected ? Theme.Success : Theme.Canvas);
        using var border = new Pen(selected ? Theme.Success : Theme.Muted);
        g.FillPath(fill, shape);
        g.DrawPath(border, shape);
        if (selected)
            Theme.DrawCheck(g, Theme.Canvas, bounds);
    }

    private static GraphicsPath RoundedRectangle(Rectangle bounds, int radius)
    {
        var path = new GraphicsPath();
        path.AddRoundedRectangle(bounds, new Size(radius, radius));
        return path;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _titleFont.Dispose();
            _smallFont.Dispose();
        }
        base.Dispose(disposing);
    }
}
