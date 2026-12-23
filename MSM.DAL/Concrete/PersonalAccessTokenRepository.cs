using Microsoft.EntityFrameworkCore;
using MSM.DAL.Abstract;
using MSM.DAL.Entities;

namespace MSM.DAL.Concrete;

public class PersonalAccessTokenRepository(MsmDbContext dbContext) : IPersonalAccessTokenRepository
{
    public async Task<PersonalAccessTokenEntity> AddAsync(
        PersonalAccessTokenEntity entity,
        CancellationToken cancellationToken = default)
    {
        if (entity.Id == Guid.Empty)
            entity.Id = Guid.NewGuid();

        dbContext.PersonalAccessTokens.Add(entity);
        await dbContext.SaveChangesAsync(cancellationToken);
        return entity;
    }

    public Task<PersonalAccessTokenEntity?> GetByHashAsync(string tokenHash, CancellationToken cancellationToken = default)
        => dbContext.PersonalAccessTokens
            .AsNoTracking()
            .FirstOrDefaultAsync(t => t.TokenHash == tokenHash, cancellationToken);

    public Task<List<PersonalAccessTokenEntity>> GetByDeveloperAsync(
        Guid developerId,
        CancellationToken cancellationToken = default)
        => dbContext.PersonalAccessTokens
            .AsNoTracking()
            .Where(t => t.DeveloperId == developerId && t.RevokedAtUtc == null)
            .OrderByDescending(t => t.CreatedAtUtc)
            .ToListAsync(cancellationToken);

    public async Task<bool> RevokeAsync(
        Guid tokenId,
        Guid requesterDeveloperId,
        bool isAdmin,
        DateTime revokedAtUtc,
        CancellationToken cancellationToken = default)
    {
        var token = await dbContext.PersonalAccessTokens
            .FirstOrDefaultAsync(t => t.Id == tokenId, cancellationToken);

        if (token is null)
            return false;

        if (!isAdmin && token.DeveloperId != requesterDeveloperId)
            return false;

        _ = revokedAtUtc;
        dbContext.PersonalAccessTokens.Remove(token);
        await dbContext.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task TouchLastUsedAsync(Guid tokenId, DateTime usedAtUtc, CancellationToken cancellationToken = default)
    {
        var threshold = usedAtUtc.AddMinutes(-5);
        await dbContext.PersonalAccessTokens
            .Where(t => t.Id == tokenId && (t.LastUsedAtUtc == null || t.LastUsedAtUtc < threshold))
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.LastUsedAtUtc, usedAtUtc), cancellationToken);
    }
}
