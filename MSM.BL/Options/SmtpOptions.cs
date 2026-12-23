namespace MSM.BL.Options;

public class SmtpOptions
{
    public const string SectionName = "Smtp";

    public string? Host { get; set; }
    public int Port { get; set; } = 587;
    public bool EnableSsl { get; set; } = true;
    public string? Username { get; set; }
    public string? Password { get; set; }
    public string FromAddress { get; set; } = "noreply@myscrummaster.local";
    public string FromName { get; set; } = "MyScrumMaster Project Brain";
    public bool AllowDevPreviewCode { get; set; }

    public bool IsConfigured => !string.IsNullOrWhiteSpace(Host);
}
