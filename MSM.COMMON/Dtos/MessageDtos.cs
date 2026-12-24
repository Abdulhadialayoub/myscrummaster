namespace MSM.COMMON.Dtos;

/// <summary>PlanItemId is null for the project's team chat; otherwise the message is a note on that task.</summary>
public record PostMessageRequestDto(
    string Text,
    Guid? PlanItemId = null
);

public record ProjectMessageDto(
    Guid Id,
    Guid ProjectId,
    string ProjectName,
    Guid? PlanItemId,
    string? PlanItemTitle,
    string AuthorEmail,
    string? AuthorName,
    string Text,
    DateTime CreatedAtUtc
);
