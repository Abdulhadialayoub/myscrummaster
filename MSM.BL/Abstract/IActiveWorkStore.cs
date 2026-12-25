using MSM.COMMON.Dtos;

namespace MSM.BL.Abstract;

public interface IActiveWorkStore
{
    Task<DeveloperActivitySummaryDto> RecordHeartbeatAsync(
        DeveloperHeartbeatDto heartbeat,
        CancellationToken cancellationToken = default);

    Task<DeveloperActivitySummaryDto> RecordTaskClaimAsync(
        TaskClaimResponseDto claim,
        CancellationToken cancellationToken = default);

    Task<List<DeveloperActivitySummaryDto>> GetActiveWorkAsync(
        string? repositoryName = null,
        string? branch = null,
        CancellationToken cancellationToken = default);

    Task<DeveloperActivitySummaryDto?> GetDeveloperActivityAsync(
        string repositoryName,
        string developerEmail,
        CancellationToken cancellationToken = default);

    Task RemoveDeveloperAsync(string repositoryName, string developerEmail, CancellationToken cancellationToken = default);

    Task RemoveRepositoryAsync(string repositoryName, CancellationToken cancellationToken = default);
}
