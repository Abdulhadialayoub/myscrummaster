using MSM.COMMON.Dtos;
using MSM.COMMON.Results;

namespace MSM.BL.Abstract;

public interface IAdminService
{
    Task<AdminOverviewDto> GetOverviewAsync(CancellationToken cancellationToken = default);
    Task<ServiceResult<AdminUserSummaryDto>> UpdateUserRoleAsync(Guid targetUserId, string newRole, CancellationToken cancellationToken = default);
}
