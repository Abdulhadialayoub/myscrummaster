using MSM.COMMON.Enums;

namespace MSM.COMMON.Dtos;

public record CreatePlanItemRequestDto(
    string Title,
    string? Description,
    string? AcceptanceCriteria,
    string Priority = "Medium",
    string? AssigneeEmail = null,
    string? LinkedBranch = null,
    List<string>? TargetFiles = null,
    string? Milestone = null,
    string? Section = null
);

public record UpdatePlanItemRequestDto(
    PlanItemStatus? Status,
    string? AssigneeEmail,
    string? LinkedBranch,
    string? LinkedPrUrl,
    string? Title = null,
    string? Description = null
);

public record ImportMarkdownPlanRequestDto(
    string Markdown
);

public record PlanItemDto(
    Guid Id,
    Guid ProjectId,
    string RepositoryName,
    string Title,
    string? Description,
    string? AcceptanceCriteria,
    PlanItemStatus Status,
    string Priority,
    string? AssigneeEmail,
    string? AssigneeName,
    string? LinkedBranch,
    string? LinkedPrUrl,
    List<string> TargetFiles,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc,
    string? Milestone = null,
    string? Section = null,
    string? UpdatedByEmail = null
);

/// <summary>Sent live to the person who got a task from someone else.</summary>
public record TaskAssignedDto(
    Guid ProjectId,
    string ProjectName,
    Guid ItemId,
    string Title,
    string AssignedBy
);
