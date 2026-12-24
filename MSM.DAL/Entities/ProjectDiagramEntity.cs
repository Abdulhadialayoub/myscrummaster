using MSM.COMMON.Enums;

namespace MSM.DAL.Entities;

public class ProjectDiagramEntity
{
    public Guid Id { get; set; }
    public Guid ProjectId { get; set; }
    public string Title { get; set; } = string.Empty;
    public DiagramKind Kind { get; set; }
    public string Source { get; set; } = string.Empty;
    public DateTime UpdatedAtUtc { get; set; }
    public string? UpdatedByEmail { get; set; }
}
