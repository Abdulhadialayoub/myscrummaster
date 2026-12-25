using System.Collections.Concurrent;
using System.Text.Json;
using MSM.CLI.Concrete;
using MSM.CLI.Git;
using MSM.CLI.Init;
using MSM.COMMON.Dtos;

namespace MSM.TRAY;

/// <summary>Offers the Git repositories on this computer, those of the user's projects first.</summary>
internal sealed class RepositoryPickerForm : ThemedForm
{
    private static readonly TimeSpan SearchTime = TimeSpan.FromSeconds(10);

    private readonly CardList _list = new("repositories", "Repositories on this computer", Theme.Surface);
    private readonly Label _status = new() { Name = "status", AutoSize = true, ForeColor = Theme.Muted, Text = "Looking for Git repositories on this computer...", Margin = new Padding(3, 8, 3, 0) };
    private readonly ThemedButton _add = new("add", "&Add Repository", primary: true) { Enabled = false };
    private readonly CancellationTokenSource _closed = new();

    public string? SelectedPath { get; private set; }

    /// <param name="watched">Repositories that are already added, so they are left out.</param>
    /// <param name="loadProjects">The user's projects on the server.</param>
    public RepositoryPickerForm(IReadOnlyCollection<string> watched, Func<CancellationToken, Task<List<ProjectSummaryDto>>> loadProjects)
        : base("Add a repository")
    {
        ClientSize = new Size(560, 480);
        MinimumSize = new Size(400, 340);
        MinimizeBox = false;

        var browse = new ThemedButton("browse", "&Browse...");
        var cancel = new ThemedButton("cancel", "Cancel") { DialogResult = DialogResult.Cancel };
        Controls.Add(CreateColumn(2,
            CreateTitle("Which repository do you work in?"),
            new Label { AutoSize = true, ForeColor = Theme.Muted, Text = "The app reads the names of the files you change, never their contents.", Margin = new Padding(3, 0, 3, 10) },
            _list,
            _status,
            CreateButtons(_add, browse, cancel)));
        AcceptButton = _add;
        CancelButton = cancel;

        _list.SelectedIndexChanged += (_, _) => _add.Enabled = _list.SelectedItem is not null;
        _list.DoubleClick += (_, _) => ChooseSelected();
        _add.Click += (_, _) => ChooseSelected();
        browse.Click += (_, _) => Browse();
        Shown += async (_, _) => await LoadAsync(watched, loadProjects);
        FormClosed += (_, _) => _closed.Cancel();
    }

    private void ChooseSelected()
    {
        if (_list.SelectedItem is CardItem { Value: string path })
            Choose(path);
    }

    private void Browse()
    {
        using var dialog = new FolderBrowserDialog
        {
            Description = "Select a Git repository to watch (read-only)",
            UseDescriptionForTitle = true,
            ShowNewFolderButton = false
        };
        if (dialog.ShowDialog(this) == DialogResult.OK)
            Choose(dialog.SelectedPath);
    }

    private void Choose(string path)
    {
        SelectedPath = path;
        DialogResult = DialogResult.OK;
    }

    private async Task LoadAsync(IReadOnlyCollection<string> watched, Func<CancellationToken, Task<List<ProjectSummaryDto>>> loadProjects)
    {
        try
        {
            var projectsTask = LoadProjectsAsync(loadProjects);
            var names = new ConcurrentDictionary<string, string>();
            await Task.Run(async () =>
            {
                using var limit = CancellationTokenSource.CreateLinkedTokenSource(_closed.Token);
                limit.CancelAfter(SearchTime);
                var paths = RepositoryFinder.Find(RepositoryFinder.DefaultRoots(), limit.Token).Except(watched, StringComparer.OrdinalIgnoreCase);
                await Parallel.ForEachAsync(paths, new ParallelOptions { MaxDegreeOfParallelism = 8, CancellationToken = _closed.Token },
                    async (path, token) => names[path] = await GitInspector.ResolveRepositoryNameAsync(path, token));
            }, _closed.Token);
            var projects = await projectsTask;
            if (IsDisposed)
                return;

            var cards = names
                .Select(repo => (Path: repo.Key, Project: projects.Find(p => RepositorySetup.IsRepository(p, repo.Value))))
                .OrderBy(repo => repo.Project is null)
                .ThenBy(repo => Path.GetFileName(repo.Path), StringComparer.OrdinalIgnoreCase)
                .Select(repo => new CardItem(Path.GetFileName(repo.Path), repo.Path, repo.Path, repo.Project is null ? null : $"Project: {repo.Project.Name}"))
                .ToArray();
            _list.Items.AddRange(cards);
            _status.Text = cards.Length == 0
                ? "No other Git repository was found. Choose Browse to select its folder."
                : "Not in the list? Choose Browse to select its folder.";
            if (cards.Length > 0)
            {
                _list.SelectedIndex = 0;
                _list.Focus();
            }
        }
        catch (OperationCanceledException) when (_closed.IsCancellationRequested)
        {
        }
    }

    /// <summary>The list also works without the server; then no repository shows its project.</summary>
    private async Task<List<ProjectSummaryDto>> LoadProjectsAsync(Func<CancellationToken, Task<List<ProjectSummaryDto>>> loadProjects)
    {
        try
        {
            return await loadProjects(_closed.Token);
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or JsonException or ObjectDisposedException)
        {
            return [];
        }
    }
}
