namespace MSM.TRAY;

/// <summary>Small window above the clock that follows an update from "found" to "finished". Closing it stops a running download.</summary>
internal sealed class UpdateForm : CornerMessageForm
{
    private readonly Panel _bar = new() { Name = "bar", AccessibleName = "Download", AccessibleRole = AccessibleRole.ProgressBar, Dock = DockStyle.Fill, Height = 6, Margin = new Padding(0, 14, 0, 2), BackColor = Theme.Selected };
    private readonly Panel _done = new() { BackColor = Theme.Success, Location = Point.Empty };
    private FlowLayoutPanel? _buttons;

    public UpdateForm() : base("MyScrumMaster Update")
    {
        _bar.Controls.Add(_done);
        Table.Controls.Add(_bar, 0, 2);
        Table.SetColumnSpan(_bar, 2);
    }

    /// <summary>Fills the window and opens it when it is not open yet.</summary>
    /// <param name="actions">Buttons from right to left. The first one is the main one.</param>
    public void ShowStep(string title, string text, Color accent, params (string Text, Action OnClick)[] actions)
    {
        SuspendLayout();
        SetMessage(title, text, accent);
        _bar.Visible = false;

        _buttons?.Dispose();
        _buttons = CreateButtons([.. actions.Select((action, i) =>
        {
            var button = new ThemedButton($"action{i}", action.Text, primary: i == 0 && actions.Length > 1);
            button.Click += (_, _) => action.OnClick();
            return button;
        })]);
        Table.Controls.Add(_buttons, 0, 3);
        Table.SetColumnSpan(_buttons, 2);
        ResumeLayout(true);
        Show();
    }

    /// <param name="part">From 0 to 1.</param>
    public void ShowProgress(double part)
    {
        _bar.Visible = true;
        _done.Size = new Size((int)(_bar.Width * part), _bar.Height);
        _bar.AccessibleDescription = Message.Text = part < 1 ? $"{part:P0} downloaded. The app restarts by itself." : "Installing. The app restarts by itself.";
    }
}
