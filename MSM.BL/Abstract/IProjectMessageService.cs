using MSM.COMMON.Dtos;
using MSM.COMMON.Results;

namespace MSM.BL.Abstract;

/// <summary>Team chat and task notes. Only project members may read or write them, not Super Admins.</summary>
public interface IProjectMessageService
{
    Task<ServiceResult<List<ProjectMessageDto>>> GetAsync(
        Guid projectId,
        Guid? planItemId,
        Guid requesterDeveloperId,
        string requesterEmail,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<ProjectMessageDto>> PostAsync(
        Guid projectId,
        Guid authorDeveloperId,
        string authorEmail,
        string? authorName,
        PostMessageRequestDto request,
        CancellationToken cancellationToken = default);
}
