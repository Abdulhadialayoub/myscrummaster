using System.Collections.Concurrent;
using MSM.DAL.Abstract;
using MSM.DAL.Entities;

namespace MSM.DAL.Concrete.InMemory;

public class InMemoryProjectDiagramRepository : IProjectDiagramRepository
{
    private readonly ConcurrentDictionary<Guid, ProjectDiagramEntity> _diagrams = new();

    public Task<List<ProjectDiagramEntity>> GetByProjectAsync(Guid projectId, CancellationToken cancellationToken = default)
        => Task.FromResult(_diagrams.Values.Where(d => d.ProjectId == projectId).OrderBy(d => d.Title).ToList());

    public Task SaveAsync(ProjectDiagramEntity entity, CancellationToken cancellationToken = default)
    {
        _diagrams[entity.Id] = entity;
        return Task.CompletedTask;
    }

    public Task<bool> DeleteAsync(Guid projectId, Guid id, CancellationToken cancellationToken = default)
        => Task.FromResult(
            _diagrams.TryGetValue(id, out var diagram) && diagram.ProjectId == projectId && _diagrams.TryRemove(id, out _));
}
