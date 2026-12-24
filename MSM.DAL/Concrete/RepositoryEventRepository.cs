using Microsoft.EntityFrameworkCore;
using MSM.COMMON.Enums;
using MSM.DAL.Abstract;
using MSM.DAL.Entities;

namespace MSM.DAL.Concrete;

public class RepositoryEventRepository(MsmDbContext dbContext) : IRepositoryEventRepository
{
    public async Task<RepositoryActivityEventEntity> AddAsync(
        RepositoryActivityEventEntity entity,
        CancellationToken cancellationToken = default)
    {
        if (entity.Id == Guid.Empty)
            entity.Id = Guid.NewGuid();

        dbContext.RepositoryActivityEvents.Add(entity);
        await dbContext.SaveChangesAsync(cancellationToken);
        return entity;
    }

    public Task<List<RepositoryActivityEventEntity>> GetRecentByRepositoryAsync(
        string repositoryName,
        int limit = 50,
        CancellationToken cancellationToken = default)
    {
        var normalizedRepo = repositoryName.Trim().ToLowerInvariant();
        return dbContext.RepositoryActivityEvents
            .AsNoTracking()
            .Where(e => e.RepositoryName.ToLower() == normalizedRepo)
            .OrderByDescending(e => e.OccurredAtUtc)
            .Take(limit)
            .ToListAsync(cancellationToken);
    }

    public Task<bool> ExistsByExternalIdAsync(
        string repositoryName,
        DevOpsEventType eventType,
        string externalId,
        CancellationToken cancellationToken = default)
    {
        var normalizedRepo = repositoryName.Trim().ToLowerInvariant();
        return dbContext.RepositoryActivityEvents
            .AsNoTracking()
            .AnyAsync(e => e.RepositoryName.ToLower() == normalizedRepo
                           && e.EventType == eventType
                           && e.ExternalId == externalId, cancellationToken);
    }

    public Task<int> DeleteOlderThanAsync(DateTime cutoffUtc, CancellationToken cancellationToken = default)
        => dbContext.RepositoryActivityEvents
            .Where(e => e.CreatedAtUtc < cutoffUtc)
            .ExecuteDeleteAsync(cancellationToken);
}
