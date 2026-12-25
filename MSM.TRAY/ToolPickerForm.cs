using MSM.CLI.Init;

namespace MSM.TRAY;

/// <summary>Checks which AI tools are on this computer and lets the user choose which ones to connect.</summary>
internal sealed class ToolPickerForm : ThemedForm
{
    private readonly CardList _list = new("tools", "AI tools", Theme.Surface) { SelectionMode = SelectionMode.MultiSimple };

    public IEnumerable<McpConfigFile> Chosen => _list.SelectedItems.Cast<CardItem>().Select(item => (McpConfigFile)item.Value);

    /// <param name="setup">Planned for every supported tool.</param>
    public ToolPickerForm(RepositorySetup setup) : base("Connect AI tools")
    {
        ClientSize = new Size(500, 460);
        MinimumSize = new Size(400, 360);
        MinimizeBox = false;

        var found = 0;
        foreach (var config in setup.Configs)
        {
            var tool = AiTool.All.First(t => t.Ide == config.Ide);
            var installed = tool.IsInstalled();
            var connected = config.IsConnected;
            var index = _list.Items.Add(new CardItem(
                tool.Name,
                installed ? "Found on this computer" : "Not found on this computer",
                config,
                connected ? "Connected" : null));
            _list.SetSelected(index, installed && !connected);
            if (installed)
                found++;
        }
        if (_list.Items.Count > 0)
            _list.TopIndex = 0;

        var connect = new ThemedButton("connect", "&Connect", primary: true) { DialogResult = DialogResult.OK, Enabled = _list.SelectedItems.Count > 0 };
        var cancel = new ThemedButton("cancel", "Cancel") { DialogResult = DialogResult.Cancel };
        _list.SelectedIndexChanged += (_, _) => connect.Enabled = _list.SelectedItems.Count > 0;
        Controls.Add(CreateColumn(2,
            CreateTitle($"Which AI tools use {Path.GetFileName(Path.TrimEndingDirectorySeparator(setup.Repo.RepoRoot))}?"),
            new Label
            {
                AutoSize = true,
                ForeColor = Theme.Muted,
                Margin = new Padding(3, 0, 3, 10),
                Text = found == 0
                    ? "No supported tool was found here. Choose the ones you will use."
                    : "The tools on this computer are already chosen. Click one to change that. You see every file change before it is made."
            },
            _list,
            CreateButtons(connect, cancel)));
        AcceptButton = connect;
        CancelButton = cancel;
    }
}
