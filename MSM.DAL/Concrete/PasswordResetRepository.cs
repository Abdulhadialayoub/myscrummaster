using Microsoft.EntityFrameworkCore;
using MSM.DAL.Abstract;
using MSM.DAL.Entities;

namespace MSM.DAL.Concrete;

public class PasswordResetRepository(MsmDbContext dbContext) : IPasswordResetRepository
{
    public async Task AddAsync(PasswordResetCodeEntity entity, CancellationToken cancellationToken = default)
    {
        if (entity.Id == Guid.Empty)
            entity.Id = Guid.NewGuid();

        entity.Email = entity.Email.Trim().ToLowerInvariant();
        dbContext.PasswordResetCodes.Add(entity);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public Task<PasswordResetCodeEntity?> GetLatestActiveByEmailAsync(
        string email,
        DateTime utcNow,
        CancellationToken cancellationToken = default)
    {
        var normalizedEmail = email.Trim().ToLowerInvariant();
        return dbContext.PasswordResetCodes
            .AsNoTracking()
            .Where(c => c.Email == normalizedEmail && c.UsedAtUtc == null && c.ExpiresAtUtc > utcNow)
            .OrderByDescending(c => c.CreatedAtUtc)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task InvalidateAllForDeveloperAsync(
        Guid developerId,
        DateTime utcNow,
        CancellationToken cancellationToken = default)
    {
        var activeCodes = await dbContext.PasswordResetCodes
            .Where(c => c.DeveloperId == developerId && c.UsedAtUtc == null)
            .ToListAsync(cancellationToken);

        if (activeCodes.Count == 0)
            return;

        foreach (var item in activeCodes)
        {
            item.UsedAtUtc = utcNow;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task UpdateAsync(PasswordResetCodeEntity entity, CancellationToken cancellationToken = default)
    {
        var existing = await dbContext.PasswordResetCodes
            .FirstOrDefaultAsync(c => c.Id == entity.Id, cancellationToken);
        if (existing is null)
            return;

        existing.UsedAtUtc = entity.UsedAtUtc;
        existing.FailedAttempts = entity.FailedAttempts;
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
