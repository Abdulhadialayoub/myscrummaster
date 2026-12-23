using MSM.COMMON.Enums;

namespace MSM.DAL.Entities;

public class ProjectPlanItemEntity
{
    public Guid Id { get; set; }
    public Guid ProjectId { get; set; }
    public string RepositoryName { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? AcceptanceCriteria { get; set; }
    public string? Milestone { get; set; }
    public string? Section { get; set; }
    public PlanItemStatus Status { get; set; } = PlanItemStatus.Todo;
    public string Priority { get; set; } = "Medium";
    public string? AssigneeEmail { get; set; }
    public string? AssigneeName { get; set; }
    public string? LinkedBranch { get; set; }
    public string? LinkedPrUrl { get; set; }
    public string TargetFilesJson { get; set; } = "[]";
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
    public string? UpdatedByEmail { get; set; }
}
