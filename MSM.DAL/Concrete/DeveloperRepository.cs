using Microsoft.EntityFrameworkCore;
using MSM.DAL.Abstract;
using MSM.DAL.Entities;

namespace MSM.DAL.Concrete;

public class DeveloperRepository(MsmDbContext dbContext) : IDeveloperRepository
{
    public async Task<DeveloperEntity> UpsertAsync(
        string email,
        string? displayName,
        string? azureUniqueName,
        DateTime seenAtUtc,
        CancellationToken cancellationToken = default)
    {
        var normalizedEmail = email.Trim().ToLowerInvariant();
        var existing = await dbContext.Developers
            .FirstOrDefaultAsync(d => d.Email == normalizedEmail, cancellationToken);

        if (existing is not null)
        {
            if (!string.IsNullOrWhiteSpace(displayName))
                existing.DisplayName = displayName.Trim();

            if (!string.IsNullOrWhiteSpace(azureUniqueName))
                existing.AzureUniqueName = azureUniqueName.Trim();

            existing.LastSeenAtUtc = seenAtUtc;
            await dbContext.SaveChangesAsync(cancellationToken);
            return existing;
        }

        var entity = new DeveloperEntity
        {
            Id = Guid.NewGuid(),
            Email = normalizedEmail,
            DisplayName = string.IsNullOrWhiteSpace(displayName) ? null : displayName.Trim(),
            AzureUniqueName = string.IsNullOrWhiteSpace(azureUniqueName) ? null : azureUniqueName.Trim(),
            Role = "Developer",
            CreatedAtUtc = seenAtUtc,
            LastSeenAtUtc = seenAtUtc
        };

        dbContext.Developers.Add(entity);
        await dbContext.SaveChangesAsync(cancellationToken);
        return entity;
    }

    public Task<DeveloperEntity?> GetByEmailAsync(string email, CancellationToken cancellationToken = default)
    {
        var normalizedEmail = email.Trim().ToLowerInvariant();
        return dbContext.Developers
            .AsNoTracking()
            .FirstOrDefaultAsync(d => d.Email == normalizedEmail, cancellationToken);
    }

    public Task<DeveloperEntity?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
        => dbContext.Developers.AsNoTracking().FirstOrDefaultAsync(d => d.Id == id, cancellationToken);

    public async Task<DeveloperEntity> CreateAsync(DeveloperEntity entity, CancellationToken cancellationToken = default)
    {
        if (entity.Id == Guid.Empty)
            entity.Id = Guid.NewGuid();
        entity.Email = entity.Email.Trim().ToLowerInvariant();
        dbContext.Developers.Add(entity);
        await dbContext.SaveChangesAsync(cancellationToken);
        return entity;
    }

    public async Task UpdateAsync(DeveloperEntity entity, CancellationToken cancellationToken = default)
    {
        var existing = await dbContext.Developers.FirstOrDefaultAsync(d => d.Id == entity.Id, cancellationToken);
        if (existing is null)
            return;

        existing.DisplayName = entity.DisplayName;
        existing.AzureUniqueName = entity.AzureUniqueName;
        existing.Role = entity.Role;
        existing.PasswordHash = entity.PasswordHash;
        existing.ExternalSubjectId = entity.ExternalSubjectId;
        existing.LastSeenAtUtc = entity.LastSeenAtUtc;
        existing.TwoFactorEnabled = entity.TwoFactorEnabled;
        existing.TwoFactorSecretProtected = entity.TwoFactorSecretProtected;
        existing.TwoFactorPendingSecretProtected = entity.TwoFactorPendingSecretProtected;
        existing.TwoFactorRecoveryCodesJson = entity.TwoFactorRecoveryCodesJson;
        existing.TwoFactorEnabledAtUtc = entity.TwoFactorEnabledAtUtc;
        existing.LastTotpStepUsed = entity.LastTotpStepUsed;
        existing.TokensValidAfterUtc = entity.TokensValidAfterUtc;
        existing.DisabledAtUtc = entity.DisabledAtUtc;
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task DeleteAsync(DeveloperEntity entity, CancellationToken cancellationToken = default)
    {
        dbContext.PersonalAccessTokens.RemoveRange(
            await dbContext.PersonalAccessTokens.Where(t => t.DeveloperId == entity.Id).ToListAsync(cancellationToken));
        dbContext.PasswordResetCodes.RemoveRange(
            await dbContext.PasswordResetCodes.Where(c => c.DeveloperId == entity.Id).ToListAsync(cancellationToken));
        dbContext.Developers.RemoveRange(
            await dbContext.Developers.Where(d => d.Id == entity.Id).ToListAsync(cancellationToken));
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public Task<List<DeveloperEntity>> GetAllAsync(CancellationToken cancellationToken = default)
        => dbContext.Developers
            .AsNoTracking()
            .OrderByDescending(d => d.CreatedAtUtc)
            .ToListAsync(cancellationToken);

    public Task<int> CountAsync(CancellationToken cancellationToken = default)
        => dbContext.Developers.CountAsync(cancellationToken);
}
