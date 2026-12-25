using MSM.COMMON.Errors;
using MSM.COMMON.Results;
using MSM.DAL.Abstract;
using MSM.DAL.Entities;

namespace MSM.BL.Helpers;

public static class ProjectMembershipHelper
{
    /// <summary>The one rule for "has access to this project": an Active member with this id or email.</summary>
    public static ProjectMemberEntity? FindActiveMember(
        this IEnumerable<ProjectMemberEntity> members,
        Guid developerId,
        string email)
    {
        var trimmedEmail = email.Trim();
        return members.FirstOrDefault(m =>
            string.Equals(m.Status, "Active", StringComparison.OrdinalIgnoreCase)
            && (m.DeveloperId == developerId
                || string.Equals(m.Email, trimmedEmail, StringComparison.OrdinalIgnoreCase)));
    }

    /// <summary>The accounts of everyone who has access, to send them a live event.</summary>
    public static List<Guid> GetActiveDeveloperIds(this IReadOnlyCollection<ProjectMemberEntity> members)
        => [.. members
            .Where(m => m.DeveloperId.HasValue && members.FindActiveMember(m.DeveloperId.Value, m.Email) is not null)
            .Select(m => m.DeveloperId!.Value)];

    /// <summary>Loads the project, or says why this person may not use it.</summary>
    public static async Task<ServiceResult<ProjectEntity>> EnsureAccessAsync(
        this IProjectRepository projectRepository,
        Guid projectId,
        Guid requesterDeveloperId,
        string requesterEmail,
        bool isGlobalAdmin,
        CancellationToken cancellationToken)
    {
        var project = await projectRepository.GetByIdAsync(projectId, cancellationToken);
        if (project is null)
            return ServiceResult<ProjectEntity>.NotFound(ApiErrorCodes.ProjectNotFound, "Project not found.");

        if (isGlobalAdmin)
            return ServiceResult<ProjectEntity>.Ok(project);

        var members = await projectRepository.GetMembersAsync(projectId, cancellationToken);
        return members.FindActiveMember(requesterDeveloperId, requesterEmail) is null
            ? ServiceResult<ProjectEntity>.Forbidden(ApiErrorCodes.ProjectAccessDenied, "You are not a member of this project.")
            : ServiceResult<ProjectEntity>.Ok(project);
    }
}
