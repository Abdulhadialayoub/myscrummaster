namespace MSM.COMMON.Dtos;

public record TaskClaimRequestDto(
    string DeveloperEmail,
    string? DeveloperName,
    string RepositoryName,
    string ActiveBranch,
    string Summary,
    List<string> PlannedFiles
);

public record TaskClaimResponseDto(
    Guid ClaimId,
    string DeveloperEmail,
    string? DeveloperName,
    string RepositoryName,
    string ActiveBranch,
    string Summary,
    List<string> PlannedFiles,
    DateTime CreatedAtUtc,
    DateTime ExpiresAtUtc
);
