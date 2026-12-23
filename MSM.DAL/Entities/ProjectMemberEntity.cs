namespace MSM.DAL.Entities;

public class ProjectMemberEntity
{
    public Guid Id { get; set; }
    public Guid ProjectId { get; set; }
    public Guid? DeveloperId { get; set; }
    public string Email { get; set; } = string.Empty;
    public string? DisplayName { get; set; }
    public string Role { get; set; } = "Member";
    public string Status { get; set; } = "Active";
    public DateTime JoinedAtUtc { get; set; }
}
