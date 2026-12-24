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
    DateTime CreatedAtUtc,
    List<MessageMentionDto> Mentions
)
{
    public bool IsMentioned(string? email)
        => Mentions is not null && Mentions.Exists(m => m.Emails.Contains(email, StringComparer.OrdinalIgnoreCase));
}

/// <summary>A member's name in the text: where it starts, its length with the @, and who it means.</summary>
public record MessageMentionDto(int Start, int Length, List<string> Emails);
