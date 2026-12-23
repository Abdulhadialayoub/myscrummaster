using System.Collections.Concurrent;
using MSM.DAL.Abstract;
using MSM.DAL.Entities;

namespace MSM.DAL.Concrete.InMemory;

public class InMemoryProjectPlanRepository : IProjectPlanRepository
{
    private readonly ConcurrentDictionary<Guid, ProjectPlanItemEntity> _items = new();

    public Task<ProjectPlanItemEntity> AddAsync(
        ProjectPlanItemEntity entity,
        CancellationToken cancellationToken = default)
    {
        if (entity.Id == Guid.Empty)
            entity.Id = Guid.NewGuid();

        _items[entity.Id] = entity;
        return Task.FromResult(entity);
    }

    public Task AddRangeAsync(
        IEnumerable<ProjectPlanItemEntity> entities,
        CancellationToken cancellationToken = default)
    {
        foreach (var entity in entities)
        {
            if (entity.Id == Guid.Empty)
                entity.Id = Guid.NewGuid();
            _items[entity.Id] = entity;
        }
        return Task.CompletedTask;
    }

    public Task<List<ProjectPlanItemEntity>> GetByProjectAsync(Guid projectId, CancellationToken cancellationToken = default)
    {
        var result = _items.Values
            .Where(i => i.ProjectId == projectId)
            .OrderBy(i => i.Status)
            .ThenByDescending(i => i.UpdatedAtUtc)
            .ToList();
        return Task.FromResult(result);
    }

    public Task<List<ProjectPlanItemEntity>> GetByRepositoryAsync(string repositoryName, CancellationToken cancellationToken = default)
    {
        var result = _items.Values
            .Where(i => string.Equals(i.RepositoryName, repositoryName.Trim(), StringComparison.OrdinalIgnoreCase))
            .OrderBy(i => i.Status)
            .ThenByDescending(i => i.UpdatedAtUtc)
            .ToList();
        return Task.FromResult(result);
    }

    public Task<ProjectPlanItemEntity?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        _items.TryGetValue(id, out var item);
        return Task.FromResult(item);
    }

    public Task<ProjectPlanItemEntity?> UpdateAsync(
        ProjectPlanItemEntity entity,
        CancellationToken cancellationToken = default)
    {
        if (!_items.ContainsKey(entity.Id))
            return Task.FromResult<ProjectPlanItemEntity?>(null);

        _items[entity.Id] = entity;
        return Task.FromResult<ProjectPlanItemEntity?>(entity);
    }

    public Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken = default)
        => Task.FromResult(_items.TryRemove(id, out _));
}
