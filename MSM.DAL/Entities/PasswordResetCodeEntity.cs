namespace MSM.DAL.Entities;

public class PasswordResetCodeEntity
{
    public Guid Id { get; set; }
    public Guid DeveloperId { get; set; }
    public string Email { get; set; } = string.Empty;
    public string CodeHash { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; }
    public DateTime ExpiresAtUtc { get; set; }
    public DateTime? UsedAtUtc { get; set; }
    public int FailedAttempts { get; set; }
}
