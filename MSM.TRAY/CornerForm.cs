using System.Runtime.InteropServices;

namespace MSM.TRAY;

/// <summary>A small window above the clock that does not take the focus. Several of them stand on top of each other.</summary>
internal abstract class CornerForm : ThemedForm
{
    private const float FadeSeconds = 0.3f;

    // From the bottom to the top.
    private static readonly List<CornerForm> Stack = [];

    private bool _windowsDrawsBorder;

    protected CornerForm(string title) : base(title)
    {
        BackColor = Theme.Surface;
        FormBorderStyle = FormBorderStyle.None;
        Padding = new Padding(1); // The border.
        ShowInTaskbar = false;
        DoubleBuffered = true;
        StartPosition = FormStartPosition.Manual;
        AccessibleRole = AccessibleRole.Alert;
    }

    // The user may be typing somewhere else.
    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            var parameters = base.CreateParams;
            parameters.ExStyle |= 0x8; // WS_EX_TOPMOST. The TopMost property would take the focus.
            return parameters;
        }
    }

    /// <summary>Off when the user turned animations off in Windows.</summary>
    protected static bool Animate => SystemInformation.UIEffectsEnabled;

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        // Windows 11 rounds the corners and adds a shadow. Windows 10 refuses, and OnPaint draws the border.
        var round = 2; // DWMWCP_ROUND
        var border = ColorTranslator.ToWin32(Theme.Border);
        _windowsDrawsBorder = DwmSetWindowAttribute(Handle, 33, ref round, sizeof(int)) == 0 // DWMWA_WINDOW_CORNER_PREFERENCE
            && DwmSetWindowAttribute(Handle, 34, ref border, sizeof(int)) == 0; // DWMWA_BORDER_COLOR
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        Stack.Add(this);
        Arrange();
    }

    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        Arrange();
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        base.OnFormClosed(e);
        Stack.Remove(this);
        Arrange();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (_windowsDrawsBorder)
            return;
        using var border = new Pen(Theme.Border);
        e.Graphics.DrawRectangle(border, 0, 0, Width - 1, Height - 1);
    }

    /// <summary>Screen readers read this text.</summary>
    protected void Announce(string text)
    {
        AccessibleName = text;
        AccessibilityNotifyClients(AccessibleEvents.NameChange, -1);
    }

    /// <summary>Fades the window and closes it.</summary>
    /// <param name="seconds">Time since it should disappear; negative while it still has time.</param>
    protected void FadeOut(float seconds)
    {
        if (seconds >= FadeSeconds || (seconds > 0 && !Animate))
            Close();
        else if (seconds > 0)
            Opacity = 1 - seconds / FadeSeconds;
    }

    private static void Arrange()
    {
        var area = Screen.PrimaryScreen!.WorkingArea;
        var bottom = area.Bottom;
        foreach (var form in Stack)
        {
            var gap = form.LogicalToDeviceUnits(bottom == area.Bottom ? 16 : 8);
            form.Location = new Point(area.Right - form.Width - form.LogicalToDeviceUnits(16), bottom - gap - form.Height);
            bottom = form.Top;
        }
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);
}

/// <summary>A corner window with the logo, a title, and a text.</summary>
internal abstract class CornerMessageForm : CornerForm
{
    private const int TextWidth = 290;

    private readonly PictureBox _logo = new() { SizeMode = PictureBoxSizeMode.AutoSize, Margin = new Padding(0, 2, 14, 0) };
    private readonly Label _title = new() { Name = "title", AutoSize = true, Font = new Font("Segoe UI Semibold", 11f), Margin = new Padding(0, 0, 0, 4), UseMnemonic = false };

    protected Label Message { get; } = new() { Name = "text", AutoSize = true, ForeColor = Theme.Muted, UseMnemonic = false, Margin = new Padding(0) };

    /// <summary>The logo is in the first column, the title and text are in the second one. More rows and columns can follow.</summary>
    protected TableLayoutPanel Table { get; } = new() { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 2, Location = new Point(1, 1), Margin = Padding.Empty, Padding = new Padding(18, 16, 18, 14) };

    protected CornerMessageForm(string title) : base(title)
    {
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        _title.MaximumSize = new Size(TextWidth, 0);
        Message.MinimumSize = new Size(TextWidth, 0);
        Message.MaximumSize = new Size(TextWidth, 0);
        Table.Controls.Add(_logo, 0, 0);
        Table.SetRowSpan(_logo, 2);
        Table.Controls.Add(_title, 1, 0);
        Table.Controls.Add(Message, 1, 1);
        Controls.Add(Table);
        Disposed += (_, _) => _logo.Image?.Dispose();
    }

    protected void SetMessage(string title, string text, Color accent)
    {
        var logo = _logo.Image;
        _logo.Image = Theme.CreateLogo(LogicalToDeviceUnits(40), accent);
        logo?.Dispose();
        _title.Text = title;
        Message.Text = text;
        Announce($"{title}. {text}");
    }
}
