using MSM.COMMON.Dtos;

namespace MSM.BL.Abstract;

public interface ITaskClaimService
{
    Task<TaskClaimResponseDto> ClaimAsync(TaskClaimRequestDto request, CancellationToken cancellationToken = default);
}
