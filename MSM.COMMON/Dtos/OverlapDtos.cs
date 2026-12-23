using MSM.COMMON.Enums;

namespace MSM.COMMON.Dtos;

public record OverlapCheckRequestDto(
    string RequesterEmail,
    string RepositoryName,
    string? ActiveBranch,
    string TaskDescription,
    List<string>? PlannedFiles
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
    DateTime LastActivityUtc
);

public record OverlapCheckResponseDto(
    bool HasOverlap,
    OverlapStatus Status,
    List<OverlapMatchDto> Matches,
    string Recommendation
);
