using MSM.BL.Options;
using MSM.COMMON.Dtos;
using MSM.COMMON.Enums;

namespace MSM.BL.Concrete;

internal sealed class StoredDeveloperState
{
    public string DeveloperEmail { get; set; } = string.Empty;
    public string? DeveloperName { get; set; }
    public string RepositoryName { get; set; } = string.Empty;
    public string ActiveBranch { get; set; } = string.Empty;
    public List<ActiveFileDto> ModifiedFiles { get; set; } = [];
    public string? ClaimedTaskSummary { get; set; }
    public List<string> PlannedFiles { get; set; } = [];
    public DateTime? ClaimExpiresAtUtc { get; set; }
    public DateTime LastHeartbeatUtc { get; set; }

    /// <summary>An empty repository or branch means "any".</summary>
    public bool Matches(string? repositoryName, string? branch)
        => (string.IsNullOrWhiteSpace(repositoryName)
            || string.Equals(RepositoryName, repositoryName.Trim(), StringComparison.OrdinalIgnoreCase))
           && (string.IsNullOrWhiteSpace(branch)
               || string.Equals(ActiveBranch, branch.Trim(), StringComparison.OrdinalIgnoreCase));

    public DeveloperActivitySummaryDto ToSummary(DateTime utcNow, BrainOptions options)
    {
        var claimActive = ClaimExpiresAtUtc.HasValue && ClaimExpiresAtUtc.Value > utcNow;
        var status = ComputeStatus(LastHeartbeatUtc, utcNow, options);

        return new DeveloperActivitySummaryDto(
            DeveloperEmail,
            DeveloperName,
            RepositoryName,
            ActiveBranch,
            status,
            ModifiedFiles,
            claimActive ? ClaimedTaskSummary : null,
            claimActive ? PlannedFiles : [],
            LastHeartbeatUtc);
    }

    public static ActivityStatus ComputeStatus(DateTime lastHeartbeatUtc, DateTime utcNow, BrainOptions options)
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
