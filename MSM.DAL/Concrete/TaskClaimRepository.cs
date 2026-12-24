using Microsoft.EntityFrameworkCore;
using MSM.DAL.Abstract;
using MSM.DAL.Entities;

namespace MSM.DAL.Concrete;

public class TaskClaimRepository(MsmDbContext dbContext) : ITaskClaimRepository
{
    public async Task<TaskClaimEntity> AddAsync(TaskClaimEntity entity, CancellationToken cancellationToken = default)
    {
        if (entity.Id == Guid.Empty)
            entity.Id = Guid.NewGuid();

        dbContext.TaskClaims.Add(entity);
        await dbContext.SaveChangesAsync(cancellationToken);
        return entity;
    }

    public Task<List<TaskClaimEntity>> GetActiveByRepositoryAsync(
        string repositoryName,
        DateTime utcNow,
        CancellationToken cancellationToken = default)
    {
        var normalizedRepo = repositoryName.Trim().ToLowerInvariant();
        return dbContext.TaskClaims
            .AsNoTracking()
            .Where(c => c.IsActive && c.ExpiresAtUtc > utcNow && c.RepositoryName.ToLower() == normalizedRepo)
            .OrderByDescending(c => c.CreatedAtUtc)
            .ToListAsync(cancellationToken);
    }

    public async Task DeactivateByDeveloperAndRepoAsync(
        string developerEmail,
        string repositoryName,
        CancellationToken cancellationToken = default)
    {
        var normalizedEmail = developerEmail.Trim().ToLowerInvariant();
        var normalizedRepo = repositoryName.Trim().ToLowerInvariant();

        var activeClaims = await dbContext.TaskClaims
            .Where(c => c.IsActive
                        && c.DeveloperEmail.ToLower() == normalizedEmail
                        && c.RepositoryName.ToLower() == normalizedRepo)
            .ToListAsync(cancellationToken);

        if (activeClaims.Count == 0)
            return;

        foreach (var claim in activeClaims)
            claim.IsActive = false;

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public Task<int> DeleteExpiredBeforeAsync(DateTime cutoffUtc, CancellationToken cancellationToken = default)
        => dbContext.TaskClaims
            .Where(c => c.ExpiresAtUtc < cutoffUtc)
            .ExecuteDeleteAsync(cancellationToken);
}
