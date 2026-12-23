using MSM.COMMON.Dtos;
using MSM.COMMON.Results;

namespace MSM.BL.Abstract;

public interface IAzureDevOpsSyncService
{
    Task<ServiceResult<AzureDevOpsSyncResultDto>> SyncProjectAsync(
        Guid projectId,
        Guid requesterDeveloperId,
        string requesterEmail,
        bool isGlobalAdmin,
        CancellationToken cancellationToken = default);
}
