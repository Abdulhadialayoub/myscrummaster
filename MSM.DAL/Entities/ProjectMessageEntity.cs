namespace MSM.DAL.Entities;

public class ProjectMessageEntity
{
    public Guid Id { get; set; }
    public Guid ProjectId { get; set; }
    /// <summary>Null for the project's team chat.</summary>
    public Guid? PlanItemId { get; set; }
    public string AuthorEmail { get; set; } = string.Empty;
    public string? AuthorName { get; set; }
    /// <summary>Encrypted by the business layer.</summary>
    public string Text { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; }
}
