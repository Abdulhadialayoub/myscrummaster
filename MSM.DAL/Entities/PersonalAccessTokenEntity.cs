namespace MSM.DAL.Entities;

public class PersonalAccessTokenEntity
{
    public Guid Id { get; set; }
    public Guid DeveloperId { get; set; }
    public string DeveloperEmail { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string TokenPrefix { get; set; } = string.Empty;
    public string TokenHash { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? LastUsedAtUtc { get; set; }
    public DateTime ExpiresAtUtc { get; set; }
    public DateTime? RevokedAtUtc { get; set; }
}
