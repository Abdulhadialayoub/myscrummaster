namespace MSM.COMMON.Dtos;

public record AzureDevOpsConfigRequestDto(
    string OrganizationUrl,
    string ProjectName,
    string RepositoryName,
    string? PersonalAccessToken
);

public record AzureDevOpsConfigSummaryDto(
    bool IsConfigured,
    string? OrganizationUrl,
    string? ProjectName,
    string? RepositoryName,
    bool HasPat,
    DateTime? LastSyncedAtUtc
);

public record AzureDevOpsSyncResultDto(
    int CommitsImported,
    int PullRequestsImported,
    DateTime SyncedAtUtc,
    string Message
);
