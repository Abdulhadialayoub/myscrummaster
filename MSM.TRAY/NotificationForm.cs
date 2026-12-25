using System.Runtime.InteropServices;

namespace MSM.TRAY;

/// <summary>A notification in the design of the app. A click opens what it is about.</summary>
internal sealed class NotificationForm : CornerMessageForm
{
    private const int MaxOpen = 3;
    private const float VisibleSeconds = 7;
    private const int AwaySeconds = 60;

    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 30 };
    private readonly System.Diagnostics.Stopwatch _clock = new();

    private NotificationForm(string title, string text, Color accent, Action onClick) : base("MyScrumMaster Notification")
    {
        var close = new IconButton("close", "\uE711") { AccessibleName = "Close", ForeColor = Theme.Muted, Anchor = AnchorStyles.Top | AnchorStyles.Right, TabStop = false };
        close.Click += (_, _) => Close();
        Table.ColumnCount = 3;
        Table.Padding = new Padding(18, 14, 8, 16);
        Table.Controls.Add(close, 2, 0);
        Table.SetRowSpan(close, 2);
        SetMessage(title, text, accent);

        foreach (var part in Table.Controls.Cast<Control>().Where(c => c != close).Append(Table))
        {
            part.Cursor = Cursors.Hand;
            part.Click += (_, _) =>
            {
                Close();
                onClick();
            };
        }
        _timer.Tick += (_, _) => Advance();
        _timer.Start();
        Disposed += (_, _) => _timer.Dispose();
    }

    /// <summary>False while a game, a presentation, or another full screen app runs. Windows keeps its own notifications for later then.</summary>
    public static bool CanShow
        => SHQueryUserNotificationState(out var state) != 0 || state is not (2 or 3 or 4); // QUNS_BUSY, QUNS_RUNNING_D3D_FULL_SCREEN, QUNS_PRESENTATION_MODE

    public static void Show(string title, string text, Color accent, Action onClick)
    {
        var open = Application.OpenForms.OfType<NotificationForm>().ToList();
        if (open.Count >= MaxOpen)
            open[0].Close();
        new NotificationForm(title, text, accent, onClick).Show();
    }

    /// <summary>Time passes only while somebody can see it: not while the mouse is on it, and not while the user is away.</summary>
    private void Advance()
    {
        if (Bounds.Contains(MousePosition) || IsUserAway())
        {
            _clock.Stop();
            Opacity = 1;
            return;
        }
        _clock.Start();
        FadeOut((float)_clock.Elapsed.TotalSeconds - VisibleSeconds);
    }

    private static bool IsUserAway()
    {
        var input = new LastInputInfo { Size = (uint)Marshal.SizeOf<LastInputInfo>() };
        return GetLastInputInfo(ref input) && unchecked((uint)Environment.TickCount - input.Time) > AwaySeconds * 1000;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct LastInputInfo
    {
        public uint Size;
        public uint Time;
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetLastInputInfo(ref LastInputInfo info);

    [DllImport("shell32.dll")]
    private static extern int SHQueryUserNotificationState(out int state);
}
