using System.Collections.Concurrent;
using MSM.COMMON.Enums;
using MSM.DAL.Abstract;
using MSM.DAL.Entities;

namespace MSM.DAL.Concrete.InMemory;

public class InMemoryRepositoryEventRepository : IRepositoryEventRepository
{
    private readonly ConcurrentQueue<RepositoryActivityEventEntity> _events = new();

    public Task<RepositoryActivityEventEntity> AddAsync(
        RepositoryActivityEventEntity entity,
        CancellationToken cancellationToken = default)
    {
        if (entity.Id == Guid.Empty)
            entity.Id = Guid.NewGuid();

        _events.Enqueue(entity);
        return Task.FromResult(entity);
    }

    public Task<List<RepositoryActivityEventEntity>> GetRecentByRepositoryAsync(
        string repositoryName,
        int limit = 50,
        CancellationToken cancellationToken = default)
    {
        var result = _events
            .Where(e => string.Equals(e.RepositoryName, repositoryName.Trim(), StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(e => e.OccurredAtUtc)
            .Take(limit)
            .ToList();

        return Task.FromResult(result);
    }

    public Task<bool> ExistsByExternalIdAsync(
        string repositoryName,
        DevOpsEventType eventType,
        string externalId,
        CancellationToken cancellationToken = default)
    {
        var exists = _events.Any(e =>
            string.Equals(e.RepositoryName, repositoryName.Trim(), StringComparison.OrdinalIgnoreCase)
            && e.EventType == eventType
            && string.Equals(e.ExternalId, externalId, StringComparison.Ordinal));
        return Task.FromResult(exists);
    }
}
