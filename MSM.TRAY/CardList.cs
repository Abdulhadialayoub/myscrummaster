using System.Drawing.Drawing2D;

namespace MSM.TRAY;

/// <param name="Value">What the card stands for.</param>
/// <param name="Alert">Shows the badge as a warning.</param>
internal sealed record CardItem(string Title, string Subtitle, object Value, string? Badge = null, bool Alert = false)
{
    // Can change while the card is in a list, without selecting the card again.
    public string Subtitle { get; set; } = Subtitle;

    // Screen readers read this text.
    public override string ToString() => string.Join(", ", new[] { Title, Badge, Subtitle }.Where(part => !string.IsNullOrEmpty(part)));
}

/// <summary>A dark list of cards with initials, a title, and a smaller text. With multiple selection, each card shows a check box.</summary>
internal sealed class CardList : ListBox
{
    private readonly Font _titleFont = new("Segoe UI Semibold", 9.75f);
    private readonly Font _smallFont = new("Segoe UI", 9f);
    private readonly ToolTip _tip = new();
    private CardItem? _tipItem;

    private readonly int _subtitleLines;

    public CardList(string name, string accessibleName, Color background, int subtitleLines = 1)
    {
        _subtitleLines = subtitleLines;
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
        ItemHeight = LogicalToDeviceUnits(40) + _smallFont.Height * _subtitleLines;
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        Invalidate();
    }

    /// <summary>Shows the whole text of the card, because long lines are cut.</summary>
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var index = IndexFromPoint(e.Location);
        var item = index >= 0 && index < Items.Count ? Items[index] as CardItem : null;
        if (item == _tipItem)
            return;
        _tipItem = item;
        _tip.SetToolTip(this, item is null ? null : $"{item.Title}\n{item.Subtitle}");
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
        var textHeight = _titleFont.Height + _smallFont.Height * _subtitleLines;
        var top = card.Top + (card.Height - textHeight) / 2;
        var textRight = right;
        if (item.Badge is not null)
        {
            // Beside the title, a longer text below keeps the whole width.
            var badgeRow = _subtitleLines > 1 ? new Rectangle(left, top, 0, _titleFont.Height) : card;
            var width = TextRenderer.MeasureText(g, item.Badge, _smallFont, Size.Empty, TextFormatFlags.NoPadding).Width;
            TextRenderer.DrawText(g, item.Badge, _smallFont, new Rectangle(right - width, badgeRow.Top, width, badgeRow.Height), item.Alert ? Theme.Danger : Theme.Success, TextFormatFlags.NoPadding | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            right -= width + gap;
            if (_subtitleLines == 1)
                textRight = right;
        }

        const TextFormatFlags Plain = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;
        // The end of a path says more than its start.
        var cut = _subtitleLines > 1 ? TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis
            : TextFormatFlags.SingleLine | (Path.IsPathRooted(item.Subtitle) ? TextFormatFlags.PathEllipsis : TextFormatFlags.EndEllipsis);
        TextRenderer.DrawText(g, item.Title, _titleFont, new Rectangle(left, top, right - left, _titleFont.Height), Theme.Text, Plain | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
        TextRenderer.DrawText(g, item.Subtitle, _smallFont, new Rectangle(left, top + _titleFont.Height, textRight - left, _smallFont.Height * _subtitleLines), Theme.Muted, Plain | cut);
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
            _tip.Dispose();
        }
        base.Dispose(disposing);
    }
}
