using MSM.COMMON.Enums;

namespace MSM.DAL.Entities;

public class RepositoryActivityEventEntity
{
    public Guid Id { get; set; }
    public string RepositoryName { get; set; } = string.Empty;
    public DevOpsEventType EventType { get; set; }
    public string? ExternalId { get; set; }
    public string? ExternalUrl { get; set; }
    public string? AuthorEmail { get; set; }
    public string? AuthorName { get; set; }
    public string? SourceBranch { get; set; }
    public string? TargetBranch { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Summary { get; set; } = string.Empty;
    public string ChangedFilesJson { get; set; } = "[]";
    public DateTime OccurredAtUtc { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}
