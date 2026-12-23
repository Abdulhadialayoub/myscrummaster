using System.Collections.Concurrent;
using MSM.DAL.Abstract;
using MSM.DAL.Entities;

namespace MSM.DAL.Concrete.InMemory;

public class InMemoryPersonalAccessTokenRepository : IPersonalAccessTokenRepository
{
    private readonly ConcurrentDictionary<Guid, PersonalAccessTokenEntity> _tokens = new();

    public Task<PersonalAccessTokenEntity> AddAsync(
        PersonalAccessTokenEntity entity,
        CancellationToken cancellationToken = default)
    {
        if (entity.Id == Guid.Empty)
            entity.Id = Guid.NewGuid();

        _tokens[entity.Id] = entity;
        return Task.FromResult(entity);
    }

    public Task<PersonalAccessTokenEntity?> GetByHashAsync(string tokenHash, CancellationToken cancellationToken = default)
    {
        var token = _tokens.Values.FirstOrDefault(t => string.Equals(t.TokenHash, tokenHash, StringComparison.Ordinal));
        return Task.FromResult(token);
    }

    public Task<List<PersonalAccessTokenEntity>> GetByDeveloperAsync(
        Guid developerId,
        CancellationToken cancellationToken = default)
    {
        var result = _tokens.Values
            .Where(t => t.DeveloperId == developerId && t.RevokedAtUtc == null)
            .OrderByDescending(t => t.CreatedAtUtc)
            .ToList();
        return Task.FromResult(result);
    }

    public Task<bool> RevokeAsync(
        Guid tokenId,
        Guid requesterDeveloperId,
        bool isAdmin,
        DateTime revokedAtUtc,
        CancellationToken cancellationToken = default)
    {
        if (!_tokens.TryGetValue(tokenId, out var token))
            return Task.FromResult(false);

        if (!isAdmin && token.DeveloperId != requesterDeveloperId)
            return Task.FromResult(false);

        _ = revokedAtUtc;
        _tokens.TryRemove(tokenId, out _);
        return Task.FromResult(true);
    }

    public Task TouchLastUsedAsync(Guid tokenId, DateTime usedAtUtc, CancellationToken cancellationToken = default)
    {
        if (_tokens.TryGetValue(tokenId, out var token))
            token.LastUsedAtUtc = usedAtUtc;

        return Task.CompletedTask;
    }
}
