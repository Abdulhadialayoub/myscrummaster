namespace MSM.TRAY;

/// <summary>The app's own message box. The dot of the logo shows how serious the message is.</summary>
internal sealed class MessageDialog : ThemedForm
{
    private const int TextWidth = 560;

    private MessageDialog(string text, Color accent, string confirm, string? cancel, bool cancelFirst) : base("MyScrumMaster")
    {
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MinimizeBox = false;
        ShowInTaskbar = false;
        TopMost = true;
        AccessibleDescription = text;

        var logo = new PictureBox { Image = Theme.CreateLogo(LogicalToDeviceUnits(40), accent), SizeMode = PictureBoxSizeMode.AutoSize, Margin = new Padding(0, 0, 14, 0) };
        var message = new Label { Name = "message", Text = text, AutoSize = true, MaximumSize = new Size(TextWidth, 0), Margin = new Padding(0, 6, 0, 0), UseMnemonic = false };
        var yes = new ThemedButton("confirm", confirm, primary: !cancelFirst) { DialogResult = DialogResult.Yes };
        var buttons = CreateButtons(yes);
        AcceptButton = CancelButton = yes;
        if (cancel is not null)
        {
            var no = new ThemedButton("cancel", cancel, primary: cancelFirst) { DialogResult = DialogResult.No };
            buttons.Controls.Add(no);
            CancelButton = no;
            if (cancelFirst)
                AcceptButton = no;
        }

        var layout = new TableLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 2, Padding = new Padding(20, 18, 20, 14) };
        layout.Controls.Add(logo, 0, 0);
        layout.Controls.Add(message, 1, 0);
        layout.Controls.Add(buttons, 0, 1);
        layout.SetColumnSpan(buttons, 2);
        buttons.Margin = new Padding(0, 18, 0, 0);
        Controls.Add(layout);
        ActiveControl = (Button)AcceptButton;
        Disposed += (_, _) => logo.Image?.Dispose();
    }

    public static void ShowInfo(string text) => Open(text, Theme.Success, "Close", null, false);

    public static void ShowWarning(string text) => Open(text, Theme.Warning, "Close", null, false);

    /// <param name="risky">Enter then chooses to cancel.</param>
    public static bool Ask(string text, string confirm, string cancel = "Cancel", bool risky = false)
        => Open(text, risky ? Theme.Warning : Theme.Success, confirm, cancel, risky);

    private static bool Open(string text, Color accent, string confirm, string? cancel, bool cancelFirst)
    {
        using var dialog = new MessageDialog(text, accent, confirm, cancel, cancelFirst);
        return dialog.ShowDialog() == DialogResult.Yes;
    }
}
