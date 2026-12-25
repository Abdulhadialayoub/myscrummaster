using MSM.COMMON.Dtos;
using MSM.COMMON.Enums;

namespace MSM.CLI.Watcher;

/// <summary>A notification that names the project in its title and says who did what in its text.</summary>
public sealed record TeamNews(string Title, string Text);

/// <summary>Collects what teammates did, so the tray can show it as one message instead of one per change.</summary>
public sealed class TeamDigest(string myEmail)
{
    private const int MaxNames = 3;
    private const int MaxLines = 4;

    private readonly Dictionary<string, string> _names = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<(string Repository, string Email)> _started = [];
    private HashSet<(string Repository, string Email)>? _present;
    private HashSet<string>? _reportedProjects;
    private Dictionary<Guid, PlanItemStatus> _reported = [];
    private Dictionary<string, string> _projects = new(StringComparer.OrdinalIgnoreCase);
    private List<PlanItemDto> _tasks = [];

    public static string StatusLabel(PlanItemStatus status) => status switch
    {
        PlanItemStatus.InProgress => "In Progress",
        PlanItemStatus.InReview => "In Review",
        PlanItemStatus.Done => "Done",
        _ => "To Do"
    };

    /// <summary>What a person works on now: the tasks of their AI agents, else their announced task, else their changed files or branch.</summary>
    public static string WorkOf(DeveloperActivitySummaryDto developer)
    {
        var agentTasks = (developer.Agents ?? []).SelectMany(a => a.Tasks.Select(task => $"{a.Name}: {task}")).ToList();
        if (agentTasks.Count > 0)
            return string.Join(", ", agentTasks);
        if (!string.IsNullOrWhiteSpace(developer.ClaimedTaskSummary))
            return developer.ClaimedTaskSummary;
        return developer.ModifiedFiles.Count switch
        {
            0 => $"On branch {developer.ActiveBranch}",
            1 => $"Editing {Path.GetFileName(developer.ModifiedFiles[0].RelativePath)}",
            var count => $"Editing {count} files on {developer.ActiveBranch}"
        };
    }

    /// <summary>The project's display name, or the repository name while the project is not loaded.</summary>
    public string ProjectName(string repository) => _projects.GetValueOrDefault(repository, repository);

    /// <summary>The first call only learns who is already working.</summary>
    public void ObserveActivity(IEnumerable<DeveloperActivitySummaryDto> developers)
    {
        // Idle still counts as present, so a short break is not reported as a new start.
        var present = developers.Where(d => d.Status != ActivityStatus.Stale && !IsMe(d.DeveloperEmail)).ToList();
        foreach (var developer in present.Where(d => !string.IsNullOrWhiteSpace(d.DeveloperName)))
            _names[developer.DeveloperEmail] = developer.DeveloperName!;

        var now = present.Select(d => (d.RepositoryName.ToLowerInvariant(), d.DeveloperEmail.ToLowerInvariant())).ToHashSet();
        if (_present is not null)
            _started.UnionWith(now.Except(_present));
        _present = now;
    }

    /// <summary>
    /// Takes the display name of each project by repository.
    /// The first call, and the first time a project appears, only learn the tasks that already exist.
    /// </summary>
    public void ObservePlan(IReadOnlyDictionary<string, string> projects, IEnumerable<PlanItemDto> tasks)
    {
        _projects = new Dictionary<string, string>(projects, StringComparer.OrdinalIgnoreCase);
        _tasks = [.. tasks];
        if (_reportedProjects is null)
            RememberPlan();
    }

    /// <summary>What happened since the last call, or null when nothing did.</summary>
    public TeamNews? TakeNews()
    {
        var news = _started
            .GroupBy(s => s.Repository)
            .Select(g => (Project: ProjectName(g.Key), Text: $"{Join(g.Select(s => NameOf(s.Email)))} started working"))
            .Concat(_tasks
                .Where(t => _reportedProjects?.Contains(t.RepositoryName) == true && !IsMe(t.UpdatedByEmail))
                .Select(t => (Task: t, Action: ActionOf(t)))
                .Where(c => c.Action is not null)
                .GroupBy(c => (Project: ProjectName(c.Task.RepositoryName), Person: NameOf(c.Task.UpdatedByEmail), c.Action))
                .Select(g => (g.Key.Project, Text: $"{g.Key.Person} {g.Key.Action}: {Join(g.Select(c => c.Task.Title))}")))
            .ToList();

        _started.Clear();
        if (_reportedProjects is not null)
            RememberPlan();
        if (news.Count == 0)
            return null;

        var projects = news.Select(n => n.Project).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var lines = news.Select(n => projects.Count == 1 ? n.Text : $"{n.Project}: {n.Text}").ToList();
        if (lines.Count > MaxLines)
            lines = [.. lines.Take(MaxLines - 1), $"and {lines.Count - MaxLines + 1} more updates"];
        return new TeamNews(
            projects.Count == 1 ? $"News from {projects[0]}" : $"News from {projects.Count} projects",
            string.Join('\n', lines));
    }

    private string? ActionOf(PlanItemDto task)
    {
        if (!_reported.TryGetValue(task.Id, out var before))
            return "added";
        if (before == task.Status)
            return null;
        return task.Status == PlanItemStatus.Done ? "finished" : $"moved to {StatusLabel(task.Status)}";
    }

    private void RememberPlan()
    {
        _reportedProjects = new HashSet<string>(_projects.Keys, StringComparer.OrdinalIgnoreCase);
        _reported = _tasks.ToDictionary(t => t.Id, t => t.Status);
    }

    private string NameOf(string? email)
        => string.IsNullOrWhiteSpace(email) ? "Someone" : _names.GetValueOrDefault(email, email);

    private bool IsMe(string? email) => string.Equals(email?.Trim(), myEmail.Trim(), StringComparison.OrdinalIgnoreCase);

    private static string Join(IEnumerable<string> values)
    {
        var all = values.ToList();
        return string.Join(", ", all.Take(MaxNames)) + (all.Count > MaxNames ? $" and {all.Count - MaxNames} more" : string.Empty);
    }
}
