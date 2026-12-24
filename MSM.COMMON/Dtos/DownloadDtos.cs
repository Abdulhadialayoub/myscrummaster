namespace MSM.COMMON.Dtos;

/// <param name="CliSha256">Lowercase hex, or null when the program is not packaged. The tray app compares it with its own files to find updates.</param>
/// <param name="TraySha256">Same as <paramref name="CliSha256"/>, for msm-tray.exe.</param>
public record DownloadInfoDto(
    bool CliAvailable,
    long CliSizeBytes,
    string? CliSha256,
    bool TrayAvailable,
    long TraySizeBytes,
    string? TraySha256,
    string InstallScriptUrl,
    string CliDownloadUrl,
    string TrayDownloadUrl
);
