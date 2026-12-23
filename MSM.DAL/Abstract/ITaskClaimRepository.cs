using MSM.DAL.Entities;

namespace MSM.DAL.Abstract;

public interface ITaskClaimRepository
{
    Task<TaskClaimEntity> AddAsync(TaskClaimEntity entity, CancellationToken cancellationToken = default);

    Task<List<TaskClaimEntity>> GetActiveByRepositoryAsync(
        string repositoryName,
        DateTime utcNow,
        CancellationToken cancellationToken = default);

    Task DeactivateByDeveloperAndRepoAsync(
        string developerEmail,
        string repositoryName,
        CancellationToken cancellationToken = default);
}
