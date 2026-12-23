using MSM.COMMON.Dtos;
using MSM.COMMON.Results;

namespace MSM.BL.Abstract;

public interface IProjectService
{
    Task<ServiceResult<ProjectDetailDto>> CreateProjectAsync(
        Guid creatorDeveloperId,
        string creatorEmail,
        string? creatorDisplayName,
        CreateProjectRequestDto request,
        CancellationToken cancellationToken = default);

    Task<List<ProjectSummaryDto>> GetMyProjectsAsync(
        Guid developerId,
        string email,
        string? displayName,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<ProjectDetailDto>> GetProjectDetailAsync(
        Guid projectId,
        Guid requesterDeveloperId,
        string requesterEmail,
        bool isGlobalAdmin,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<ProjectMemberDto>> AddMemberAsync(
        Guid projectId,
        Guid requesterDeveloperId,
        string requesterEmail,
        bool isGlobalAdmin,
        AddProjectMemberRequestDto request,
        CancellationToken cancellationToken = default);

    Task<ServiceResult> RemoveMemberAsync(
        Guid projectId,
        Guid memberId,
        Guid requesterDeveloperId,
        string requesterEmail,
        bool isGlobalAdmin,
        CancellationToken cancellationToken = default);

    Task<ServiceResult> DeleteProjectAsync(
        Guid projectId,
        Guid requesterDeveloperId,
        string requesterEmail,
        bool isGlobalAdmin,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<string>> RegenerateInviteCodeAsync(
        Guid projectId,
        Guid requesterDeveloperId,
        string requesterEmail,
        bool isGlobalAdmin,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<ProjectDetailDto>> JoinByInviteCodeAsync(
        Guid developerId,
        string email,
        string? displayName,
        string inviteCode,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<AzureDevOpsConfigSummaryDto>> UpdateAzureDevOpsConfigAsync(
        Guid projectId,
        Guid requesterDeveloperId,
        string requesterEmail,
        bool isGlobalAdmin,
        AzureDevOpsConfigRequestDto request,
        CancellationToken cancellationToken = default);

    Task EnsureDefaultProjectForAdminAsync(CancellationToken cancellationToken = default);
}
