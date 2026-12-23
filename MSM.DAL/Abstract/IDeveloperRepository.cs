using MSM.DAL.Entities;

namespace MSM.DAL.Abstract;

public interface IDeveloperRepository
{
    Task<DeveloperEntity> UpsertAsync(
        string email,
        string? displayName,
        string? azureUniqueName,
        DateTime seenAtUtc,
        CancellationToken cancellationToken = default);

    Task<DeveloperEntity?> GetByEmailAsync(string email, CancellationToken cancellationToken = default);
    Task<DeveloperEntity?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<DeveloperEntity> CreateAsync(DeveloperEntity entity, CancellationToken cancellationToken = default);
    Task UpdateAsync(DeveloperEntity entity, CancellationToken cancellationToken = default);
    /// <summary>Deletes the account with its access tokens and password reset codes.</summary>
    Task DeleteAsync(DeveloperEntity entity, CancellationToken cancellationToken = default);
    Task<List<DeveloperEntity>> GetAllAsync(CancellationToken cancellationToken = default);
    Task<int> CountAsync(CancellationToken cancellationToken = default);
}
