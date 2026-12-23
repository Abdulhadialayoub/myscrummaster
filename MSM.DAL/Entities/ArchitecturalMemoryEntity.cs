using Pgvector;

namespace MSM.DAL.Entities;

public class ArchitecturalMemoryEntity
{
    public Guid Id { get; set; }
    public string RepositoryName { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
    public string RelatedFilesJson { get; set; } = "[]";
    public string? SourceReference { get; set; }
    public Vector? Embedding { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}
