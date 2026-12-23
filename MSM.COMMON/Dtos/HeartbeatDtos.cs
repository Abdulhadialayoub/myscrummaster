namespace MSM.COMMON.Dtos;

public record ActiveFileDto(
    string RelativePath,
    DateTime LastModifiedUtc,
    bool IsStaged,
    string ChangeType = "modified",
    int? LinesAdded = null,
    int? LinesDeleted = null,
    List<string>? ChangedSymbols = null
);

public record DeveloperHeartbeatDto(
    string DeveloperEmail,
    string? DeveloperName,
    string RepositoryName,
    string ActiveBranch,
    List<ActiveFileDto> ModifiedFiles,
    DateTime TimestampUtc
);
