using System.Collections.Concurrent;
using MSM.DAL.Abstract;
using MSM.DAL.Entities;

namespace MSM.DAL.Concrete.InMemory;

public class InMemoryPasswordResetRepository : IPasswordResetRepository
{
    private readonly ConcurrentDictionary<Guid, PasswordResetCodeEntity> _codes = new();

    public Task AddAsync(PasswordResetCodeEntity entity, CancellationToken cancellationToken = default)
    {
        if (entity.Id == Guid.Empty)
            entity.Id = Guid.NewGuid();

        entity.Email = entity.Email.Trim().ToLowerInvariant();
        _codes[entity.Id] = entity;
        return Task.CompletedTask;
    }

    public Task<PasswordResetCodeEntity?> GetLatestActiveByEmailAsync(
        string email,
        DateTime utcNow,
        CancellationToken cancellationToken = default)
    {
        var normalizedEmail = email.Trim().ToLowerInvariant();
        var latest = _codes.Values
            .Where(c => c.Email == normalizedEmail && c.UsedAtUtc is null && c.ExpiresAtUtc > utcNow)
            .OrderByDescending(c => c.CreatedAtUtc)
            .FirstOrDefault();
        return Task.FromResult(latest);
    }

    public Task InvalidateAllForDeveloperAsync(
        Guid developerId,
        DateTime utcNow,
        CancellationToken cancellationToken = default)
    {
        foreach (var item in _codes.Values.Where(c => c.DeveloperId == developerId && c.UsedAtUtc is null))
        {
            item.UsedAtUtc = utcNow;
        }

        return Task.CompletedTask;
    }

    public Task UpdateAsync(PasswordResetCodeEntity entity, CancellationToken cancellationToken = default)
    {
        _codes[entity.Id] = entity;
        return Task.CompletedTask;
    }
}
