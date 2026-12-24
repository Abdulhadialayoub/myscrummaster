namespace MSM.COMMON.Dtos;

public sealed record AdminUserSummaryDto(
    Guid Id,
    string Email,
    string? DisplayName,
    string Role,
    bool HasPassword,
    int ProjectCount,
    DateTime CreatedAtUtc,
    DateTime LastSeenAtUtc,
    DateTime? DisabledAtUtc);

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

public sealed record UpdateUserStatusRequestDto(bool Disabled);

public sealed record CreateUserRequestDto(string Email, string? DisplayName, string Role);

/// <summary>The password is returned only here; the server keeps just its hash.</summary>
public sealed record CreatedUserDto(AdminUserSummaryDto User, string TemporaryPassword);

/// <summary>How long commits, pull requests and task claims are kept. 0 keeps them forever.</summary>
public sealed record ActivityRetentionDto(int Hours);

public sealed record ActivityCleanupResultDto(int Deleted);
