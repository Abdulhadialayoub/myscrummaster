namespace MSM.DAL.Entities;

public class ProjectEntity
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string RepositoryName { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string InviteCode { get; set; } = string.Empty;
    public Guid CreatedByDeveloperId { get; set; }
    public DateTime CreatedAtUtc { get; set; }

    public string? AzureDevOpsOrgUrl { get; set; }
    public string? AzureDevOpsProject { get; set; }
    public string? AzureDevOpsRepository { get; set; }
    public string? AzureDevOpsPat { get; set; }
    public DateTime? LastDevOpsSyncAtUtc { get; set; }
}
