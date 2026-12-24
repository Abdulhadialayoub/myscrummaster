using MSM.COMMON.Enums;

namespace MSM.COMMON.Dtos;

public record DeveloperActivitySummaryDto(
    string DeveloperEmail,
    string? DeveloperName,
    string RepositoryName,
    string ActiveBranch,
    ActivityStatus Status,
    List<ActiveFileDto> ModifiedFiles,
    string? ClaimedTaskSummary,
    List<string> PlannedFiles,
    DateTime LastHeartbeatUtc,
    List<AgentWorkDto>? Agents = null
);

public record TeamActivityResponseDto(
    string? RepositoryName,
    DateTime GeneratedAtUtc,
    List<DeveloperActivitySummaryDto> ActiveDevelopers
);
