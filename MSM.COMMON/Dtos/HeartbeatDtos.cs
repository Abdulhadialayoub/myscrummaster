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
    DateTime TimestampUtc,
    AgentWorkDto? Agent = null
);

/// <summary>One running AI agent of a developer. Without tasks it is not working on anything now; subagents can add several.</summary>
public record AgentWorkDto(
    string Id,
    string Name,
    List<string> Tasks,
    List<string> Files
);
