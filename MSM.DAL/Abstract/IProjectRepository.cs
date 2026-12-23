using MSM.DAL.Entities;

namespace MSM.DAL.Abstract;

public interface IProjectRepository
{
    Task<ProjectEntity> CreateProjectAsync(
        ProjectEntity project,
        ProjectMemberEntity ownerMember,
        CancellationToken cancellationToken = default);

    Task<ProjectEntity?> GetByIdAsync(Guid projectId, CancellationToken cancellationToken = default);

    Task<ProjectEntity?> GetByRepositoryNameAsync(string repositoryName, CancellationToken cancellationToken = default);

    Task<ProjectEntity?> GetByInviteCodeAsync(string inviteCode, CancellationToken cancellationToken = default);

    Task<List<(ProjectEntity Project, ProjectMemberEntity? Membership, int MemberCount)>> GetProjectsForDeveloperAsync(
        Guid developerId,
        string email,
        CancellationToken cancellationToken = default);

    Task<List<(ProjectEntity Project, int MemberCount)>> GetAllProjectsWithMemberCountsAsync(
        CancellationToken cancellationToken = default);

    Task<Dictionary<string, int>> GetProjectCountsByEmailAsync(
        CancellationToken cancellationToken = default);

    Task<List<ProjectMemberEntity>> GetMembersAsync(Guid projectId, CancellationToken cancellationToken = default);

    Task<ProjectMemberEntity> UpsertMemberAsync(
        ProjectMemberEntity member,
        CancellationToken cancellationToken = default);

    Task<bool> RemoveMemberAsync(Guid projectId, Guid memberId, CancellationToken cancellationToken = default);

    Task<ProjectEntity?> UpdateInviteCodeAsync(
        Guid projectId,
        string newInviteCode,
        CancellationToken cancellationToken = default);

    Task LinkPendingInvitesAsync(
        Guid developerId,
        string email,
        string? displayName,
        CancellationToken cancellationToken = default);

    Task<ProjectEntity?> UpdateAzureDevOpsConfigAsync(
        Guid projectId,
        string? orgUrl,
        string? azProject,
        string? azRepo,
        string? pat,
        DateTime? lastSyncedAtUtc,
        CancellationToken cancellationToken = default);
}
