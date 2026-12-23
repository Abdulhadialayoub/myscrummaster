using System.Security.Cryptography;
using MSM.BL.Abstract;
using MSM.BL.Helpers;
using MSM.COMMON.Dtos;
using MSM.COMMON.Enums;
using MSM.COMMON.Errors;
using MSM.COMMON.Results;
using MSM.DAL.Abstract;
using MSM.DAL.Entities;

namespace MSM.BL.Concrete;

public class AdminService(
    IDeveloperRepository developerRepository,
    IProjectRepository projectRepository,
    IActiveWorkStore activeWorkStore,
    TimeProvider timeProvider) : IAdminService
{
    // Without look-alike characters, because people may type it by hand.
    private const string PasswordCharacters = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnpqrstuvwxyz23456789";

    public async Task<AdminOverviewDto> GetOverviewAsync(CancellationToken cancellationToken = default)
    {
        var developers = await developerRepository.GetAllAsync(cancellationToken);
        var projects = await projectRepository.GetAllProjectsWithMemberCountsAsync(cancellationToken);
        var projectCountsByEmail = await projectRepository.GetProjectCountsByEmailAsync(cancellationToken);
        var activeWork = await activeWorkStore.GetActiveWorkAsync(null, null, cancellationToken);

        var userDtos = developers
            .Select(d => ToSummary(d, projectCountsByEmail))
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

        var adminCount = developers.Count(IsActiveAdmin);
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

        var normalizedRole = NormalizeRole(newRole);

        if (IsActiveAdmin(developer)
            && !string.Equals(normalizedRole, "Admin", StringComparison.OrdinalIgnoreCase))
        {
            var allDevelopers = await developerRepository.GetAllAsync(cancellationToken);
            if (allDevelopers.Count(IsActiveAdmin) <= 1)
            {
                return ServiceResult<AdminUserSummaryDto>.Conflict(
                    ApiErrorCodes.AdminLastAccountProtected,
                    "Cannot demote the last Admin account.");
            }
        }

        developer.Role = normalizedRole;
        await developerRepository.UpdateAsync(developer, cancellationToken);

        return ServiceResult<AdminUserSummaryDto>.Ok(await ToSummaryAsync(developer, cancellationToken));
    }

    public async Task<ServiceResult<AdminUserSummaryDto>> SetUserDisabledAsync(
        Guid targetUserId,
        bool disabled,
        Guid requesterId,
        CancellationToken cancellationToken = default)
    {
        // Because Admins cannot disable or delete themselves, at least one active Admin always remains.
        if (targetUserId == requesterId)
            return ServiceResult<AdminUserSummaryDto>.Conflict(ApiErrorCodes.AdminOwnAccountProtected, "You cannot disable your own account.");

        var developer = await developerRepository.GetByIdAsync(targetUserId, cancellationToken);
        if (developer is null)
            return ServiceResult<AdminUserSummaryDto>.NotFound(ApiErrorCodes.UserNotFound, "User not found.");

        developer.DisabledAtUtc = disabled ? developer.DisabledAtUtc ?? timeProvider.GetUtcNow().UtcDateTime : null;
        await developerRepository.UpdateAsync(developer, cancellationToken);
        return ServiceResult<AdminUserSummaryDto>.Ok(await ToSummaryAsync(developer, cancellationToken));
    }

    public async Task<ServiceResult<CreatedUserDto>> CreateUserAsync(
        CreateUserRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        var existing = await developerRepository.GetByEmailAsync(email, cancellationToken);
        if (existing is not null && (existing.DisabledAtUtc.HasValue || !string.IsNullOrWhiteSpace(existing.PasswordHash)))
        {
            return ServiceResult<CreatedUserDto>.Conflict(
                ApiErrorCodes.AuthEmailAlreadyExists,
                $"A developer with email '{email}' already exists.");
        }

        var password = RandomNumberGenerator.GetString(PasswordCharacters, 16);
        var utcNow = timeProvider.GetUtcNow().UtcDateTime;

        // An account without a password was recorded from repository activity; the person now gets to sign in to it.
        var developer = existing ?? new DeveloperEntity { Id = Guid.NewGuid(), Email = email, CreatedAtUtc = utcNow, LastSeenAtUtc = utcNow };
        developer.Role = NormalizeRole(request.Role);
        developer.PasswordHash = PasswordHashHelper.HashPassword(password);
        if (!string.IsNullOrWhiteSpace(request.DisplayName))
            developer.DisplayName = request.DisplayName.Trim();

        if (existing is null)
            await developerRepository.CreateAsync(developer, cancellationToken);
        else
            await developerRepository.UpdateAsync(developer, cancellationToken);

        return ServiceResult<CreatedUserDto>.Ok(new CreatedUserDto(await ToSummaryAsync(developer, cancellationToken), password));
    }

    public async Task<ServiceResult> DeleteUserAsync(
        Guid targetUserId,
        Guid requesterId,
        CancellationToken cancellationToken = default)
    {
        if (targetUserId == requesterId)
            return ServiceResult.Conflict(ApiErrorCodes.AdminOwnAccountProtected, "You cannot delete your own account.");

        var developer = await developerRepository.GetByIdAsync(targetUserId, cancellationToken);
        if (developer is null)
            return ServiceResult.NotFound(ApiErrorCodes.UserNotFound, "User not found.");

        var memberships = new List<ProjectMemberEntity>();
        foreach (var (project, _, _) in await projectRepository.GetProjectsForDeveloperAsync(developer.Id, developer.Email, cancellationToken))
        {
            var members = await projectRepository.GetMembersAsync(project.Id, cancellationToken);
            var own = members.Where(m => m.DeveloperId == developer.Id
                || string.Equals(m.Email, developer.Email, StringComparison.OrdinalIgnoreCase)).ToList();
            if (own.Any(m => m.Role == "Owner") && !members.Except(own).Any(m => m.Role == "Owner"))
            {
                return ServiceResult.Conflict(
                    ApiErrorCodes.UserOwnsProject,
                    $"This user is the only owner of '{project.Name}'. Delete that project first, or disable the account instead.");
            }

            memberships.AddRange(own);
        }

        // The account goes last, so a failure in between can be retried.
        foreach (var membership in memberships)
            await projectRepository.RemoveMemberAsync(membership.ProjectId, membership.Id, cancellationToken);
        await developerRepository.DeleteAsync(developer, cancellationToken);
        return ServiceResult.Ok();
    }

    private static bool IsActiveAdmin(DeveloperEntity developer)
        => developer.DisabledAtUtc is null && string.Equals(developer.Role, "Admin", StringComparison.OrdinalIgnoreCase);

    private static string NormalizeRole(string role)
        => string.Equals(role.Trim(), "Admin", StringComparison.OrdinalIgnoreCase) ? "Admin" : "Developer";

    private async Task<AdminUserSummaryDto> ToSummaryAsync(DeveloperEntity developer, CancellationToken cancellationToken)
        => ToSummary(developer, await projectRepository.GetProjectCountsByEmailAsync(cancellationToken));

    private static AdminUserSummaryDto ToSummary(DeveloperEntity developer, Dictionary<string, int> projectCountsByEmail)
        => new(
            developer.Id,
            developer.Email,
            developer.DisplayName,
            developer.Role,
            !string.IsNullOrWhiteSpace(developer.PasswordHash),
            projectCountsByEmail.GetValueOrDefault(developer.Email, 0),
            developer.CreatedAtUtc,
            developer.LastSeenAtUtc,
            developer.DisabledAtUtc);
}
