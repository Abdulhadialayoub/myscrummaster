using System.Text;

namespace MSM.BL.Options;

public class MsmOptions
{
    public const string SectionName = "Msm";
    public const string DefaultDevSigningKey = "MSM_DEV_ONLY_SIGNING_KEY_CHANGE_IN_PRODUCTION_2026!";

    public bool RequireAuth { get; set; } = true;
    public string? ApiKey { get; set; }
    public string? WebhookSecret { get; set; }

    public string JwtSigningKey { get; set; } = DefaultDevSigningKey;
    public string? DataProtectionKey { get; set; }
    public string JwtIssuer { get; set; } = "MyScrumMasterApi";
    public string JwtAudience { get; set; } = "MyScrumMasterClients";
    public int JwtExpirationMinutes { get; set; } = 480;

    public string[] AllowedOrigins { get; set; } = [];
    public string? PublicUrl { get; set; }

    /// <summary>Set only when the website is hosted apart from the API. Page visits here are then sent there.</summary>
    public string? WebsiteUrl { get; set; }
    public string[] KnownProxies { get; set; } = [];

    public bool SeedDefaultAdmin { get; set; }
    public string DefaultAdminEmail { get; set; } = "admin@msm.local";
    public string DefaultAdminPassword { get; set; } = string.Empty;

    public bool AutoMigrate { get; set; }
    public bool TrustForwardedHeaders { get; set; }
    public bool ForceHttpsRedirection { get; set; }
    public string? CliDownloadsPath { get; set; }

    public int ActiveWindowMinutes { get; set; } = 15;
    public int IdleWindowMinutes { get; set; } = 240;
    public int StaleExpirationHours { get; set; } = 24;
    public int DefaultTaskClaimHours { get; set; } = 8;

    /// <summary>Used until a Super Admin changes it in the dashboard. 0 keeps activity forever.</summary>
    public int ActivityRetentionHours { get; set; } = 24;

    public string GetSecretEncryptionKey()
        => string.IsNullOrWhiteSpace(DataProtectionKey) ? JwtSigningKey : DataProtectionKey;

    public void ValidateForEnvironment(bool isProduction)
    {
        if (!isProduction)
            return;

        if (string.IsNullOrWhiteSpace(JwtSigningKey)
            || string.Equals(JwtSigningKey, DefaultDevSigningKey, StringComparison.Ordinal)
            || Encoding.UTF8.GetByteCount(JwtSigningKey) < 32)
        {
            throw new InvalidOperationException(
                "Production requires Msm__JwtSigningKey to be a unique secret of at least 32 UTF-8 bytes (default dev key is not allowed).");
        }

        if (SeedDefaultAdmin && DefaultAdminPassword.Trim().Length < 12)
        {
            throw new InvalidOperationException(
                "Production requires Msm__DefaultAdminPassword to have at least 12 characters when Msm__SeedDefaultAdmin is enabled.");
        }

        if (!string.IsNullOrWhiteSpace(WebsiteUrl)
            && (!Uri.TryCreate(WebsiteUrl, UriKind.Absolute, out var website)
                || website.Scheme is not ("http" or "https")
                || (Uri.TryCreate(PublicUrl, UriKind.Absolute, out var api) && api.Authority == website.Authority)))
        {
            throw new InvalidOperationException(
                "Msm__WebsiteUrl must be a full http(s) address on a different host than Msm__PublicUrl.");
        }
    }
}
