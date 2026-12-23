namespace MSM.DAL.Entities;

public class TaskClaimEntity
{
    public Guid Id { get; set; }
    public string DeveloperEmail { get; set; } = string.Empty;
    public string? DeveloperName { get; set; }
    public string RepositoryName { get; set; } = string.Empty;
    public string ActiveBranch { get; set; } = string.Empty;
    public string Summary { get; set; } = string.Empty;
    public string PlannedFilesJson { get; set; } = "[]";
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAtUtc { get; set; }
    public DateTime ExpiresAtUtc { get; set; }
}
