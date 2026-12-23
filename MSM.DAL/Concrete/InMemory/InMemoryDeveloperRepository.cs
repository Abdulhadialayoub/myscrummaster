using System.Collections.Concurrent;
using MSM.DAL.Abstract;
using MSM.DAL.Entities;

namespace MSM.DAL.Concrete.InMemory;

public class InMemoryDeveloperRepository : IDeveloperRepository
{
    private readonly ConcurrentDictionary<string, DeveloperEntity> _developers = new(StringComparer.OrdinalIgnoreCase);

    public Task<DeveloperEntity> UpsertAsync(
        string email,
        string? displayName,
        string? azureUniqueName,
        DateTime seenAtUtc,
        CancellationToken cancellationToken = default)
    {
        var normalizedEmail = email.Trim().ToLowerInvariant();
        var entity = _developers.AddOrUpdate(
            normalizedEmail,
            _ => new DeveloperEntity
            {
                Id = Guid.NewGuid(),
                Email = normalizedEmail,
                DisplayName = string.IsNullOrWhiteSpace(displayName) ? null : displayName.Trim(),
                AzureUniqueName = string.IsNullOrWhiteSpace(azureUniqueName) ? null : azureUniqueName.Trim(),
                Role = "Developer",
                CreatedAtUtc = seenAtUtc,
                LastSeenAtUtc = seenAtUtc
            },
            (_, existing) =>
            {
                if (!string.IsNullOrWhiteSpace(displayName))
                    existing.DisplayName = displayName.Trim();
                if (!string.IsNullOrWhiteSpace(azureUniqueName))
                    existing.AzureUniqueName = azureUniqueName.Trim();
                existing.LastSeenAtUtc = seenAtUtc;
                return existing;
            });

        return Task.FromResult(entity);
    }

    public Task<DeveloperEntity?> GetByEmailAsync(string email, CancellationToken cancellationToken = default)
    {
        _developers.TryGetValue(email.Trim().ToLowerInvariant(), out var entity);
        return Task.FromResult(entity);
    }

    public Task<DeveloperEntity?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var entity = _developers.Values.FirstOrDefault(d => d.Id == id);
        return Task.FromResult(entity);
    }

    public Task<DeveloperEntity> CreateAsync(DeveloperEntity entity, CancellationToken cancellationToken = default)
    {
        if (entity.Id == Guid.Empty)
            entity.Id = Guid.NewGuid();
        entity.Email = entity.Email.Trim().ToLowerInvariant();
        _developers[entity.Email] = entity;
        return Task.FromResult(entity);
    }

    public Task UpdateAsync(DeveloperEntity entity, CancellationToken cancellationToken = default)
    {
        _developers[entity.Email.Trim().ToLowerInvariant()] = entity;
        return Task.CompletedTask;
    }

    public Task DeleteAsync(DeveloperEntity entity, CancellationToken cancellationToken = default)
    {
        _developers.TryRemove(entity.Email, out _);
        return Task.CompletedTask;
    }

    public Task<List<DeveloperEntity>> GetAllAsync(CancellationToken cancellationToken = default)
        => Task.FromResult(_developers.Values
            .OrderByDescending(d => d.CreatedAtUtc)
            .ToList());

    public Task<int> CountAsync(CancellationToken cancellationToken = default)
        => Task.FromResult(_developers.Count);
}
