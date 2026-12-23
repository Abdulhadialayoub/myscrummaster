using MSM.DAL.Entities;

namespace MSM.DAL.Abstract;

public interface IPasswordResetRepository
{
    Task AddAsync(PasswordResetCodeEntity entity, CancellationToken cancellationToken = default);

    Task<PasswordResetCodeEntity?> GetLatestActiveByEmailAsync(
        string email,
        DateTime utcNow,
        CancellationToken cancellationToken = default);

    Task InvalidateAllForDeveloperAsync(
        Guid developerId,
        DateTime utcNow,
        CancellationToken cancellationToken = default);

    Task UpdateAsync(PasswordResetCodeEntity entity, CancellationToken cancellationToken = default);
}
