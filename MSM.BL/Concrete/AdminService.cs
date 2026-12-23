using MSM.BL.Abstract;
using MSM.COMMON.Dtos;
using MSM.COMMON.Enums;
using MSM.COMMON.Errors;
using MSM.COMMON.Results;
using MSM.DAL.Abstract;

namespace MSM.BL.Concrete;

public class AdminService(
    IDeveloperRepository developerRepository,
    IProjectRepository projectRepository,
    IActiveWorkStore activeWorkStore) : IAdminService
{
    public async Task<AdminOverviewDto> GetOverviewAsync(CancellationToken cancellationToken = default)
    {
        var developers = await developerRepository.GetAllAsync(cancellationToken);
        var projects = await projectRepository.GetAllProjectsWithMemberCountsAsync(cancellationToken);
        var projectCountsByEmail = await projectRepository.GetProjectCountsByEmailAsync(cancellationToken);
        var activeWork = await activeWorkStore.GetActiveWorkAsync(null, null, cancellationToken);

        var userDtos = developers
            .Select(d => new AdminUserSummaryDto(
                d.Id,
                d.Email,
                d.DisplayName,
                d.Role,
                !string.IsNullOrWhiteSpace(d.PasswordHash),
                projectCountsByEmail.GetValueOrDefault(d.Email, 0),
                d.CreatedAtUtc,
                d.LastSeenAtUtc))
            .ToList();

        var projectDtos = projects
            .Select(x => new AdminProjectSummaryDto(
                x.Project.Id,
                x.Project.Name,
                x.Project.RepositoryName,
                x.Project.InviteCode,
                x.MemberCount,
                !string.IsNullOrWhiteSpace(x.Project.AzureDevOpsOrgUrl)
                    && !string.IsNullOrWhiteSpace(x.Project.AzureDevOpsPat),
                x.Project.CreatedAtUtc))
            .ToList();

        var adminCount = userDtos.Count(u => string.Equals(u.Role, "Admin", StringComparison.OrdinalIgnoreCase));
        var activeLive = activeWork.Count(w => w.Status != ActivityStatus.Stale);

        return new AdminOverviewDto(
            userDtos.Count,
            adminCount,
            projectDtos.Count,
            activeLive,
            userDtos,
            projectDtos);
    }

    public async Task<ServiceResult<AdminUserSummaryDto>> UpdateUserRoleAsync(
        Guid targetUserId,
        string newRole,
        CancellationToken cancellationToken = default)
    {
        var developer = await developerRepository.GetByIdAsync(targetUserId, cancellationToken);
        if (developer is null)
            return ServiceResult<AdminUserSummaryDto>.NotFound(ApiErrorCodes.UserNotFound, "User not found.");

        var normalizedRole = string.Equals(newRole.Trim(), "Admin", StringComparison.OrdinalIgnoreCase)
            ? "Admin"
            : "Developer";

        if (string.Equals(developer.Role, "Admin", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(normalizedRole, "Admin", StringComparison.OrdinalIgnoreCase))
        {
            var allDevelopers = await developerRepository.GetAllAsync(cancellationToken);
            var adminCount = allDevelopers.Count(d => string.Equals(d.Role, "Admin", StringComparison.OrdinalIgnoreCase));
            if (adminCount <= 1)
            {
                return ServiceResult<AdminUserSummaryDto>.Conflict(
                    ApiErrorCodes.AdminLastAccountProtected,
                    "Cannot demote the last Admin account.");
            }
        }

        developer.Role = normalizedRole;
        await developerRepository.UpdateAsync(developer, cancellationToken);

        var projectCountsByEmail = await projectRepository.GetProjectCountsByEmailAsync(cancellationToken);
        return ServiceResult<AdminUserSummaryDto>.Ok(new AdminUserSummaryDto(
            developer.Id,
            developer.Email,
            developer.DisplayName,
            developer.Role,
            !string.IsNullOrWhiteSpace(developer.PasswordHash),
            projectCountsByEmail.GetValueOrDefault(developer.Email, 0),
            developer.CreatedAtUtc,
            developer.LastSeenAtUtc));
    }
}
