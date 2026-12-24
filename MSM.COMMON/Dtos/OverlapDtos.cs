using MSM.COMMON.Enums;

namespace MSM.COMMON.Dtos;

public record OverlapCheckRequestDto(
    string RequesterEmail,
    string RepositoryName,
    string? ActiveBranch,
    string TaskDescription,
    List<string>? PlannedFiles,
    string? AgentId = null
);

public record OverlapMatchDto(
    string DeveloperEmail,
    string? DeveloperName,
    string Branch,
    ActivityStatus ActivityStatus,
    OverlapStatus Severity,
    double ConfidenceScore,
    List<string> MatchedFiles,
    string? ActiveTaskSummary,
    DateTime LastActivityUtc,
    // Set when the match is another agent of the person who asks.
    string? OwnAgentName = null
);

public record OverlapCheckResponseDto(
    bool HasOverlap,
    OverlapStatus Status,
    List<OverlapMatchDto> Matches,
    string Recommendation
);
