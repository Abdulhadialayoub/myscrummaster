using MSM.COMMON.Enums;

namespace MSM.COMMON.Dtos;

/// <summary>Source is Mermaid text. A project has one diagram per title, so saving the same title again replaces it.</summary>
public record SaveDiagramRequestDto(
    string Title,
    DiagramKind Kind,
    string Source
);

public record ProjectDiagramDto(
    Guid Id,
    Guid ProjectId,
    string Title,
    DiagramKind Kind,
    string Source,
    DateTime UpdatedAtUtc,
    string? UpdatedByEmail
);
