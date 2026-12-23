namespace MSM.DAL.Entities;

public class DeveloperEntity
{
    public Guid Id { get; set; }
    public string Email { get; set; } = string.Empty;
    public string? DisplayName { get; set; }
    public string? AzureUniqueName { get; set; }
    public string Role { get; set; } = "Developer";
    public string? PasswordHash { get; set; }
    public string? ExternalSubjectId { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime LastSeenAtUtc { get; set; }
    public bool TwoFactorEnabled { get; set; }
    public string? TwoFactorSecretProtected { get; set; }
    public string? TwoFactorPendingSecretProtected { get; set; }
    public string? TwoFactorRecoveryCodesJson { get; set; }
    public DateTime? TwoFactorEnabledAtUtc { get; set; }
    public long? LastTotpStepUsed { get; set; }
    public DateTime? TokensValidAfterUtc { get; set; }

    /// <summary>Set while an Admin has disabled the account. It then cannot sign in or use its tokens.</summary>
    public DateTime? DisabledAtUtc { get; set; }
}
