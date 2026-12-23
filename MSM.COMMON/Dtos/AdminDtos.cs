namespace MSM.COMMON.Dtos;

public sealed record AdminUserSummaryDto(
    Guid Id,
    string Email,
    string? DisplayName,
    string Role,
    bool HasPassword,
    int ProjectCount,
    DateTime CreatedAtUtc,
    DateTime LastSeenAtUtc);

public sealed record AdminProjectSummaryDto(
    Guid Id,
    string Name,
    string RepositoryName,
    string InviteCode,
    int MemberCount,
    bool DevOpsConfigured,
    DateTime CreatedAtUtc);

public sealed record AdminOverviewDto(
    int TotalUsers,
    int AdminCount,
    int TotalProjects,
    int ActiveLiveDevelopers,
    List<AdminUserSummaryDto> Users,
    List<AdminProjectSummaryDto> Projects);

public sealed record UpdateUserRoleRequestDto(string Role);
