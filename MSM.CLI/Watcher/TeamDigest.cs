using MSM.COMMON.Dtos;
using MSM.COMMON.Enums;

namespace MSM.CLI.Watcher;

/// <summary>Collects what teammates did, so the tray can show it as one message instead of one per change.</summary>
public sealed class TeamDigest(string myEmail)
{
    private const int MaxNames = 3;

    private readonly HashSet<string> _started = new(StringComparer.OrdinalIgnoreCase);
    private HashSet<string>? _present;
    private HashSet<string>? _reportedProjects;
    private Dictionary<Guid, PlanItemStatus> _reported = [];
    private HashSet<string> _projects = [];
    private List<PlanItemDto> _tasks = [];

    /// <summary>The first call only learns who is already working.</summary>
    public void ObserveActivity(IEnumerable<DeveloperActivitySummaryDto> developers)
    {
        // Idle still counts as present, so a short break is not reported as a new start.
        var present = developers.Where(d => d.Status != ActivityStatus.Stale && !IsMe(d.DeveloperEmail)).ToList();
        if (_present is not null)
        {
            _started.UnionWith(present
                .Where(d => !_present.Contains(d.DeveloperEmail))
                .Select(d => string.IsNullOrWhiteSpace(d.DeveloperName) ? d.DeveloperEmail : d.DeveloperName));
        }

        _present = new HashSet<string>(present.Select(d => d.DeveloperEmail), StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>The first call, and the first time a project appears, only learn the tasks that already exist.</summary>
    public void ObservePlan(IEnumerable<string> projects, IEnumerable<PlanItemDto> tasks)
    {
        _projects = new HashSet<string>(projects, StringComparer.OrdinalIgnoreCase);
        _tasks = [.. tasks];
        if (_reportedProjects is null)
            RememberPlan();
    }

    /// <summary>What happened since the last call, or null when nothing did.</summary>
    public string? TakeSummary()
    {
        var changed = _tasks
            .Where(t => _reportedProjects?.Contains(t.RepositoryName) == true && !IsMe(t.UpdatedByEmail))
            .Where(t => !_reported.TryGetValue(t.Id, out var before) || before != t.Status)
            .ToList();
        var added = changed.Count(t => !_reported.ContainsKey(t.Id));
        var done = changed.Count(t => t.Status == PlanItemStatus.Done && _reported.ContainsKey(t.Id));
        var moved = changed.Count - added - done;

        var parts = new List<string>();
        if (_started.Count > 0)
        {
            var names = string.Join(", ", _started.Take(MaxNames));
            parts.Add($"{names}{(_started.Count > MaxNames ? $" and {_started.Count - MaxNames} more" : string.Empty)} started working");
        }
        if (added > 0)
            parts.Add($"{added} new {Tasks(added)}");
        if (done > 0)
            parts.Add($"{done} {Tasks(done)} done");
        if (moved > 0)
            parts.Add($"{moved} {Tasks(moved)} moved");

        _started.Clear();
        if (_reportedProjects is not null)
            RememberPlan();
        return parts.Count == 0 ? null : string.Join(" · ", parts);
    }

    private void RememberPlan()
    {
        _reportedProjects = _projects;
        _reported = _tasks.ToDictionary(t => t.Id, t => t.Status);
    }

    private bool IsMe(string? email) => string.Equals(email?.Trim(), myEmail.Trim(), StringComparison.OrdinalIgnoreCase);

    private static string Tasks(int count) => count == 1 ? "task" : "tasks";
}
