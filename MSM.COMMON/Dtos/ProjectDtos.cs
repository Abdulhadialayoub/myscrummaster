namespace MSM.COMMON.Dtos;

public record CreateProjectRequestDto(
    string Name,
    string RepositoryName,
    string? Description
);

public record AddProjectMemberRequestDto(
    string Email,
    string? DisplayName,
    string Role = "Member"
);

public record JoinProjectByCodeRequestDto(
    string InviteCode
);

public record ProjectMemberDto(
    Guid Id,
    Guid? DeveloperId,
    string Email,
    string? DisplayName,
    string Role,
    string Status,
    DateTime JoinedAtUtc
);

public record ProjectSummaryDto(
    Guid Id,
    string Name,
    string RepositoryName,
    string? Description,
    string InviteCode,
    string CurrentUserRole,
    int MemberCount,
    DateTime CreatedAtUtc
);

public record ProjectDetailDto(
    Guid Id,
    string Name,
    string RepositoryName,
    string? Description,
    string InviteCode,
    string CurrentUserRole,
    DateTime CreatedAtUtc,
    List<ProjectMemberDto> Members,
    AzureDevOpsConfigSummaryDto? AzureDevOpsConfig = null
);

public record ProjectMemberEventDto(
    Guid ProjectId,
    string ProjectName,
    string RepositoryName,
    ProjectMemberDto Member
);

/// <param name="RemovedBy">Email of the person who removed the member. Null when the member left.</param>
public record ProjectMemberLeftDto(
    Guid ProjectId,
    string ProjectName,
    string RepositoryName,
    ProjectMemberDto Member,
    string? RemovedBy
);
