using System.Collections.Concurrent;
using MSM.DAL.Abstract;
using MSM.DAL.Entities;

namespace MSM.DAL.Concrete.InMemory;

public class InMemoryTaskClaimRepository : ITaskClaimRepository
{
    private readonly ConcurrentDictionary<Guid, TaskClaimEntity> _claims = new();

    public Task<TaskClaimEntity> AddAsync(TaskClaimEntity entity, CancellationToken cancellationToken = default)
    {
        if (entity.Id == Guid.Empty)
            entity.Id = Guid.NewGuid();

        _claims[entity.Id] = entity;
        return Task.FromResult(entity);
    }

    public Task<List<TaskClaimEntity>> GetActiveByRepositoryAsync(
        string repositoryName,
        DateTime utcNow,
        CancellationToken cancellationToken = default)
    {
        var result = _claims.Values
            .Where(c => c.IsActive
                        && c.ExpiresAtUtc > utcNow
                        && string.Equals(c.RepositoryName, repositoryName.Trim(), StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(c => c.CreatedAtUtc)
            .ToList();

        return Task.FromResult(result);
    }

    public Task DeactivateByDeveloperAndRepoAsync(
        string developerEmail,
        string repositoryName,
        CancellationToken cancellationToken = default)
    {
        foreach (var claim in _claims.Values)
        {
            if (claim.IsActive
                && string.Equals(claim.DeveloperEmail, developerEmail.Trim(), StringComparison.OrdinalIgnoreCase)
                && string.Equals(claim.RepositoryName, repositoryName.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                claim.IsActive = false;
            }
        }

        return Task.CompletedTask;
    }

    public Task<int> DeleteExpiredBeforeAsync(DateTime cutoffUtc, CancellationToken cancellationToken = default)
        => Task.FromResult(_claims.Values.Count(c => c.ExpiresAtUtc < cutoffUtc && _claims.TryRemove(c.Id, out _)));
}
