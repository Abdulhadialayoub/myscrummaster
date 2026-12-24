using MSM.DAL.Entities;

namespace MSM.DAL.Abstract;

public interface IProjectDiagramRepository
{
    Task<List<ProjectDiagramEntity>> GetByProjectAsync(Guid projectId, CancellationToken cancellationToken = default);

    /// <summary>Adds the diagram, or replaces the one with the same id.</summary>
    Task SaveAsync(ProjectDiagramEntity entity, CancellationToken cancellationToken = default);

    Task<bool> DeleteAsync(Guid projectId, Guid id, CancellationToken cancellationToken = default);
}
