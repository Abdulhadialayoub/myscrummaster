namespace MSM.COMMON.Dtos;

public record ContextRequestDto(
    string RepositoryName,
    string Query,
    List<string>? Files,
    int MaxItems = 10
);

public record ContextItemDto(
    string SourceType,
    string Title,
    string Summary,
    string? AuthorEmail,
    string? Branch,
    List<string> RelatedFiles,
    DateTime OccurredAtUtc,
    string? ExternalUrl = null
);

public record ContextResponseDto(
    string RepositoryName,
    string Query,
    List<DeveloperActivitySummaryDto> RelevantActiveWork,
    List<ContextItemDto> HistoricalContext
);
