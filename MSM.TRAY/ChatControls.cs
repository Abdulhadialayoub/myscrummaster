using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace MSM.TRAY;

/// <summary>A button without a border: an icon from the icon font of Windows 10 and 11, and a short text beside it.</summary>
internal sealed class IconButton : Button
{
    private readonly string? _glyph;
    private readonly Font _iconFont = new("Segoe MDL2 Assets", 11f);
    private bool _hovered;
    private bool _sideOpen;

    /// <param name="glyph">Without it, the icon is a window with a side bar.</param>
    public IconButton(string name, string? glyph = null)
    {
        Name = name;
        _glyph = glyph;
        FlatStyle = FlatStyle.Flat; // Otherwise Windows draws the button itself in dark mode.
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Margin = new Padding(0);
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
    }

    /// <summary>The side bar in the icon is filled while the real one is open.</summary>
    public void SetSideOpen(bool open)
    {
        _sideOpen = open;
        Invalidate();
    }

    public override Size GetPreferredSize(Size proposedSize)
    {
        var size = LogicalToDeviceUnits(32);
        return new Size(Text.Length == 0 ? size : size + TextWidth + LogicalToDeviceUnits(6), size);
    }

    private int TextWidth => TextRenderer.MeasureText(Text, Font, Size.Empty, TextFormatFlags.NoPadding).Width;

    protected override void OnMouseEnter(EventArgs e)
    {
        _hovered = true;
        base.OnMouseEnter(e);
        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        _hovered = false;
        base.OnMouseLeave(e);
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent!.BackColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var shape = Theme.RoundedRectangle(new Rectangle(1, 1, Width - 3, Height - 3), LogicalToDeviceUnits(8)))
        {
            if (_hovered && Enabled)
            {
                using var fill = new SolidBrush(Theme.Selected);
                g.FillPath(fill, shape);
            }
            if (Focused && ShowFocusCues)
            {
                using var ring = new Pen(Theme.Muted);
                g.DrawPath(ring, shape);
            }
        }

        if (_glyph is null)
            DrawSideIcon(g, ForeColor);
        else
            Theme.DrawCentered(g, _glyph, _iconFont, ForeColor, new RectangleF(0, 0, Height, Height));
        if (Text.Length > 0)
            TextRenderer.DrawText(g, Text, Font, new Rectangle(Height - LogicalToDeviceUnits(2), 0, TextWidth, Height), ForeColor, TextFormatFlags.NoPadding | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
    }

    private void DrawSideIcon(Graphics g, Color color)
    {
        var width = LogicalToDeviceUnits(17);
        var height = LogicalToDeviceUnits(14);
        var frame = new Rectangle((Height - width) / 2, (Height - height) / 2, width, height);
        var side = frame with { Width = LogicalToDeviceUnits(6) };
        using var shape = Theme.RoundedRectangle(frame, LogicalToDeviceUnits(5));
        using var pen = new Pen(color, LogicalToDeviceUnits(1) * 1.3f);
        if (_sideOpen)
        {
            using var fill = new SolidBrush(color);
            g.SetClip(side);
            g.FillPath(fill, shape);
            g.ResetClip();
        }
        g.DrawPath(pen, shape);
        g.DrawLine(pen, side.Right, frame.Top, side.Right, frame.Bottom);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            _iconFont.Dispose();
        base.Dispose(disposing);
    }
}

/// <summary>The emoji panel of Windows. It writes into the text field that has the focus.</summary>
internal static class EmojiPanel
{
    /// <summary>Presses Win + period, because Windows Forms has no call that opens the panel.</summary>
    public static void Open()
    {
        const byte Windows = 0x5B; // VK_LWIN
        const byte Period = 0xBE; // VK_OEM_PERIOD
        const uint Release = 2; // KEYEVENTF_KEYUP
        keybd_event(Windows, 0, 0, UIntPtr.Zero);
        keybd_event(Period, 0, 0, UIntPtr.Zero);
        keybd_event(Period, 0, Release, UIntPtr.Zero);
        keybd_event(Windows, 0, Release, UIntPtr.Zero);
    }

    [DllImport("user32.dll")]
    private static extern void keybd_event(byte key, byte scanCode, uint flags, UIntPtr extraInfo);
}

/// <summary>One rounded box around a text field and its buttons. It grows with the text.</summary>
internal sealed class MessageBar : TableLayoutPanel
{
    private const int MaxLines = 6;

    private readonly TextBox _text;

    public MessageBar(TextBox text, params Control[] buttons)
    {
        _text = text;
        AutoSize = true;
        Dock = DockStyle.Fill;
        BackColor = Theme.Canvas;
        Padding = new Padding(12, 5, 5, 5);
        Margin = new Padding(0, 8, 0, 0);
        ColumnCount = buttons.Length + 1;
        RowCount = 1;
        ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        text.Anchor = AnchorStyles.Left | AnchorStyles.Right;
        text.Margin = new Padding(0, 0, 6, 0);
        Controls.Add(text, 0, 0);
        for (var i = 0; i < buttons.Length; i++)
        {
            ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            buttons[i].Anchor = AnchorStyles.Bottom;
            Controls.Add(buttons[i], i + 1, 0);
        }
        BackColor = Theme.Surface;
        SetStyle(ControlStyles.ResizeRedraw, true);
        text.TextChanged += (_, _) => FitText();
        text.SizeChanged += (_, _) => FitText();
        // A click beside the text still means the text.
        Click += (_, _) => text.Focus();
    }

    private void FitText()
    {
        var lines = _text.IsHandleCreated ? _text.GetLineFromCharIndex(_text.TextLength) + 1 : 1;
        _text.Height = Math.Min(lines, MaxLines) * _text.Font.Height + LogicalToDeviceUnits(2);
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        e.Graphics.Clear(Parent!.BackColor);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var shape = Theme.RoundedRectangle(new Rectangle(0, 0, Width - 1, Height - 1), LogicalToDeviceUnits(12));
        using var fill = new SolidBrush(BackColor);
        e.Graphics.FillPath(fill, shape);
    }
}

/// <summary>Shows a list or text with a thin scroll bar that appears while the mouse is over it. The bar of Windows stays outside the visible part and does the work.</summary>
internal sealed class ScrollArea : Panel
{
    private const int GutterWidth = 8;

    private readonly Control _content;
    private readonly Gutter _gutter;
    private readonly PaintWatcher _watcher;

    public ScrollArea(Control content)
    {
        _content = content;
        _gutter = new Gutter(content);
        _watcher = new PaintWatcher(Arrange);
        Dock = DockStyle.Fill;
        Margin = new Padding(0);
        content.Dock = DockStyle.None;
        Controls.Add(_gutter); // Above the content, to cover the bar of Windows.
        Controls.Add(content);
        foreach (var part in new[] { content, _gutter })
        {
            part.MouseEnter += (_, _) => _gutter.Invalidate();
            part.MouseLeave += (_, _) => _gutter.Invalidate();
        }
        content.HandleCreated += (_, _) => _watcher.AssignHandle(content.Handle);
        content.HandleDestroyed += (_, _) => _watcher.ReleaseHandle();
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        Arrange();
    }

    private void Arrange()
    {
        // Also called while the base class is still being built.
        if (_gutter is null || !_content.IsHandleCreated)
            return;

        var gutter = LogicalToDeviceUnits(GutterWidth);
        var bar = Native.HasVerticalBar(_content.Handle) ? SystemInformation.GetVerticalScrollBarWidthForDpi(DeviceDpi) : 0;
        var visible = Math.Max(0, ClientSize.Width - gutter);
        _content.SetBounds(0, 0, visible + bar, ClientSize.Height);
        _gutter.SetBounds(visible, 0, gutter, ClientSize.Height);
        _gutter.ReadPosition();
    }

    /// <summary>Every scroll repaints the content, whether it came from the wheel, a key, or new text.</summary>
    private sealed class PaintWatcher(Action painted) : NativeWindow
    {
        protected override void WndProc(ref Message m)
        {
            const int Paint = 0x000F; // WM_PAINT
            base.WndProc(ref m);
            if (m.Msg == Paint)
                painted();
        }
    }

    private sealed class Gutter : Control
    {
        private readonly Control _content;
        private Native.ScrollInfo _info;
        private int? _grabbedAt;

        public Gutter(Control content)
        {
            _content = content;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.Selectable, false);
        }

        private int Hidden => _info.Page == 0 ? 0 : Math.Max(0, _info.Max - _info.Min + 1 - (int)_info.Page);
        private int ThumbHeight => Math.Min(Height, Math.Max(LogicalToDeviceUnits(28), (int)((long)Height * _info.Page / Math.Max(1, _info.Max - _info.Min + 1))));
        private int ThumbTop => Hidden == 0 ? 0 : (int)((long)(Height - ThumbHeight) * Math.Min(Hidden, _info.Position - _info.Min) / Hidden);

        public void ReadPosition()
        {
            var info = Native.HasVerticalBar(_content.Handle) ? Native.ReadScroll(_content.Handle) : default;
            if (info.Equals(_info))
                return;
            _info = info;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(_content.BackColor);
            var isMouseOver = Parent!.RectangleToScreen(Parent.ClientRectangle).Contains(MousePosition);
            if (Hidden == 0 || (!isMouseOver && _grabbedAt is null))
                return;
            var width = LogicalToDeviceUnits(4);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using var shape = Theme.RoundedRectangle(new Rectangle(Width - width - 1, ThumbTop, width, ThumbHeight - 1), width);
            using var fill = new SolidBrush(_grabbedAt is null ? Theme.Border : Theme.Muted);
            e.Graphics.FillPath(fill, shape);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left || Hidden == 0)
                return;
            var onThumb = e.Y >= ThumbTop && e.Y <= ThumbTop + ThumbHeight;
            _grabbedAt = onThumb ? e.Y - ThumbTop : ThumbHeight / 2;
            Drag(e.Y);
            Invalidate();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (_grabbedAt is not null)
                Drag(e.Y);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            _grabbedAt = null;
            Invalidate();
        }

        private void Drag(int y)
        {
            var room = Math.Max(1, Height - ThumbHeight);
            var top = Math.Clamp(y - _grabbedAt!.Value, 0, room);
            Native.ScrollTo(_content.Handle, _info.Min + (int)((long)Hidden * top / room));
            ReadPosition();
        }
    }

    private static class Native
    {
        [StructLayout(LayoutKind.Sequential)]
        public record struct ScrollInfo
        {
            public uint Size;
            public uint Mask;
            public int Min;
            public int Max;
            public uint Page;
            public int Position;
            public int TrackPosition;
        }

        public static bool HasVerticalBar(IntPtr window) => (GetWindowLong(window, -16) & 0x00200000) != 0; // GWL_STYLE, WS_VSCROLL

        public static ScrollInfo ReadScroll(IntPtr window)
        {
            var info = new ScrollInfo { Size = (uint)Marshal.SizeOf<ScrollInfo>(), Mask = 0x7 }; // SIF_RANGE, SIF_PAGE, SIF_POS
            return GetScrollInfo(window, 1, ref info) ? info : default; // SB_VERT
        }

        // shortcut: Windows takes positions up to 65535 here, far more than the messages that the server returns at once.
        public static void ScrollTo(IntPtr window, int position)
            => SendMessage(window, 0x0115, 4 | (Math.Min(position, ushort.MaxValue) << 16), IntPtr.Zero); // WM_VSCROLL, SB_THUMBPOSITION

        [DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
        private static extern int GetWindowLong(IntPtr window, int index);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetScrollInfo(IntPtr window, int bar, ref ScrollInfo info);

        [DllImport("user32.dll", EntryPoint = "SendMessageW")]
        private static extern IntPtr SendMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam);
    }
}
