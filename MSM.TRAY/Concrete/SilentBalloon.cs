using System.Reflection;
using System.Runtime.InteropServices;

namespace MSM.TRAY.Concrete;

/// <summary>Shows a tray notification without the sound of Windows, which <see cref="NotifyIcon"/> cannot turn off.</summary>
internal static class SilentBalloon
{
    private const uint ModifyIcon = 1; // NIM_MODIFY
    private const uint HasInfo = 0x10; // NIF_INFO
    private const uint NoSound = 0x10; // NIIF_NOSOUND

    private static readonly FieldInfo? WindowField = typeof(NotifyIcon).GetField("_window", BindingFlags.Instance | BindingFlags.NonPublic);
    private static readonly FieldInfo? IdField = typeof(NotifyIcon).GetField("_id", BindingFlags.Instance | BindingFlags.NonPublic);

    public static void Show(NotifyIcon icon, string title, string text, ToolTipIcon symbol)
    {
        if (WindowField?.GetValue(icon) is NativeWindow window && IdField?.GetValue(icon) is uint id)
        {
            var data = new NotifyIconData
            {
                Size = (uint)Marshal.SizeOf<NotifyIconData>(),
                Window = window.Handle,
                Id = id,
                Flags = HasInfo,
                Tip = string.Empty,
                Info = text,
                InfoTitle = title,
                InfoFlags = (uint)symbol | NoSound // ToolTipIcon has the values of Windows.
            };
            if (Shell_NotifyIcon(ModifyIcon, ref data))
                return;
        }

        // A notification with the wrong sound is better than none.
        icon.ShowBalloonTip(5000, title, text, symbol);
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct NotifyIconData
    {
        public uint Size;
        public IntPtr Window;
        public uint Id;
        public uint Flags;
        public uint CallbackMessage;
        public IntPtr Icon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string Tip;
        public uint State;
        public uint StateMask;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
        public string Info;
        public uint Version;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)]
        public string InfoTitle;
        public uint InfoFlags;
        public Guid ItemGuid;
        public IntPtr BalloonIcon;
    }

    [DllImport("shell32.dll", EntryPoint = "Shell_NotifyIconW", CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool Shell_NotifyIcon(uint message, ref NotifyIconData data);
}
