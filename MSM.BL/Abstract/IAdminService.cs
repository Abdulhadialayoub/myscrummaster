using MSM.COMMON.Dtos;
using MSM.COMMON.Results;

namespace MSM.BL.Abstract;

public interface IAdminService
{
    Task<AdminOverviewDto> GetOverviewAsync(CancellationToken cancellationToken = default);
    Task<ServiceResult<AdminUserSummaryDto>> UpdateUserRoleAsync(Guid targetUserId, string newRole, CancellationToken cancellationToken = default);
    Task<ServiceResult<AdminUserSummaryDto>> SetUserDisabledAsync(Guid targetUserId, bool disabled, Guid requesterId, CancellationToken cancellationToken = default);
    Task<ServiceResult<CreatedUserDto>> CreateUserAsync(CreateUserRequestDto request, CancellationToken cancellationToken = default);
    Task<ServiceResult> DeleteUserAsync(Guid targetUserId, Guid requesterId, CancellationToken cancellationToken = default);
}
