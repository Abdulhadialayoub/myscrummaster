using MSM.DAL.Entities;

namespace MSM.DAL.Abstract;

public interface IPersonalAccessTokenRepository
{
    Task<PersonalAccessTokenEntity> AddAsync(PersonalAccessTokenEntity entity, CancellationToken cancellationToken = default);
    Task<PersonalAccessTokenEntity?> GetByHashAsync(string tokenHash, CancellationToken cancellationToken = default);
    Task<List<PersonalAccessTokenEntity>> GetByDeveloperAsync(Guid developerId, CancellationToken cancellationToken = default);
    Task<bool> RevokeAsync(Guid tokenId, Guid requesterDeveloperId, bool isAdmin, DateTime revokedAtUtc, CancellationToken cancellationToken = default);
    Task TouchLastUsedAsync(Guid tokenId, DateTime usedAtUtc, CancellationToken cancellationToken = default);
}
