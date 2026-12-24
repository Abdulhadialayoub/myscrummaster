using MSM.BL.Helpers;
using MSM.BL.Options;
using MSM.COMMON.Dtos;
using MSM.COMMON.Enums;

namespace MSM.BL.Concrete;

internal sealed record StoredAgentWork(AgentWorkDto Work, DateTime LastSeenUtc);

internal sealed class StoredDeveloperState
{
    // Agents report every 30 seconds, so one that was closed without a goodbye stops blocking the others soon.
    private static readonly TimeSpan AgentTimeout = TimeSpan.FromMinutes(2);

    public string DeveloperEmail { get; set; } = string.Empty;
    public string? DeveloperName { get; set; }
    public string RepositoryName { get; set; } = string.Empty;
    public string ActiveBranch { get; set; } = string.Empty;
    public List<ActiveFileDto> ModifiedFiles { get; set; } = [];
    public string? ClaimedTaskSummary { get; set; }
    public List<string> PlannedFiles { get; set; } = [];
    public DateTime? ClaimExpiresAtUtc { get; set; }
    public DateTime LastHeartbeatUtc { get; set; }
    public List<StoredAgentWork> Agents { get; set; } = [];

    /// <summary>The agents that still work, with the reported one added, updated, or removed when it has no tasks.</summary>
    public static List<StoredAgentWork> UpdateAgents(List<StoredAgentWork> agents, AgentWorkDto? reported, DateTime utcNow)
    {
        var updated = agents.FindAll(a => IsRunning(a, utcNow) && a.Work.Id != reported?.Id);
        if (reported?.Tasks.Count > 0)
        {
            var files = reported.Files.Select(PathAndTextHelper.NormalizePath).Where(f => !string.IsNullOrWhiteSpace(f)).ToList();
            updated.Add(new StoredAgentWork(reported with { Files = files }, utcNow));
        }
        return updated;
    }

    private static bool IsRunning(StoredAgentWork agent, DateTime utcNow) => utcNow - agent.LastSeenUtc <= AgentTimeout;

    /// <summary>An empty repository or branch means "any".</summary>
    public bool Matches(string? repositoryName, string? branch)
        => (string.IsNullOrWhiteSpace(repositoryName)
            || string.Equals(RepositoryName, repositoryName.Trim(), StringComparison.OrdinalIgnoreCase))
           && (string.IsNullOrWhiteSpace(branch)
               || string.Equals(ActiveBranch, branch.Trim(), StringComparison.OrdinalIgnoreCase));

    public DeveloperActivitySummaryDto ToSummary(DateTime utcNow, MsmOptions options)
    {
        var claimActive = ClaimExpiresAtUtc.HasValue && ClaimExpiresAtUtc.Value > utcNow;
        var status = ComputeStatus(LastHeartbeatUtc, utcNow, options);
        var agents = Agents.FindAll(a => IsRunning(a, utcNow)).ConvertAll(a => a.Work);

        return new DeveloperActivitySummaryDto(
            DeveloperEmail,
            DeveloperName,
            RepositoryName,
            ActiveBranch,
            status,
            ModifiedFiles,
            claimActive ? ClaimedTaskSummary : null,
            // The claim holds only the last task, so add the files of agents that run beside it.
            (claimActive ? PlannedFiles : []).Union(agents.SelectMany(a => a.Files), StringComparer.OrdinalIgnoreCase).ToList(),
            LastHeartbeatUtc,
            agents);
    }

    public static ActivityStatus ComputeStatus(DateTime lastHeartbeatUtc, DateTime utcNow, MsmOptions options)
    {
        var age = utcNow - lastHeartbeatUtc;
        if (age <= TimeSpan.FromMinutes(options.ActiveWindowMinutes))
            return ActivityStatus.Active;
        if (age <= TimeSpan.FromMinutes(options.IdleWindowMinutes))
            return ActivityStatus.Idle;
        return ActivityStatus.Stale;
    }

    public static string BuildKey(string repositoryName, string developerEmail)
        => $"{repositoryName.Trim().ToLowerInvariant()}::{developerEmail.Trim().ToLowerInvariant()}";

    public static DateTime ClampHeartbeatUtc(DateTime timestampUtc, DateTime utcNow)
    {
        if (timestampUtc == default || timestampUtc > utcNow)
            return utcNow;

        return timestampUtc;
    }
}
