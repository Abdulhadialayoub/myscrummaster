using MSM.COMMON.Enums;
using MSM.DAL.Entities;

namespace MSM.DAL.Abstract;

public interface IRepositoryEventRepository
{
    Task<RepositoryActivityEventEntity> AddAsync(
        RepositoryActivityEventEntity entity,
        CancellationToken cancellationToken = default);

    Task<List<RepositoryActivityEventEntity>> GetRecentByRepositoryAsync(
        string repositoryName,
        int limit = 50,
        CancellationToken cancellationToken = default);

    Task<bool> ExistsByExternalIdAsync(
        string repositoryName,
        DevOpsEventType eventType,
        string externalId,
        CancellationToken cancellationToken = default);

    /// <summary>Deletes events that MSM received before this time and returns how many.</summary>
    Task<int> DeleteOlderThanAsync(DateTime cutoffUtc, CancellationToken cancellationToken = default);
}
