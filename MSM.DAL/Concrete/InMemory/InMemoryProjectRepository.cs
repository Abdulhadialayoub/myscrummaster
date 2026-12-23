using System.Collections.Concurrent;
using MSM.DAL.Abstract;
using MSM.DAL.Entities;

namespace MSM.DAL.Concrete.InMemory;

public class InMemoryProjectRepository : IProjectRepository
{
    private readonly ConcurrentDictionary<Guid, ProjectEntity> _projects = new();
    private readonly ConcurrentDictionary<Guid, ProjectMemberEntity> _members = new();

    public Task<ProjectEntity> CreateProjectAsync(
        ProjectEntity project,
        ProjectMemberEntity ownerMember,
        CancellationToken cancellationToken = default)
    {
        if (project.Id == Guid.Empty)
            project.Id = Guid.NewGuid();
        if (ownerMember.Id == Guid.Empty)
            ownerMember.Id = Guid.NewGuid();

        ownerMember.ProjectId = project.Id;
        ownerMember.Email = ownerMember.Email.Trim().ToLowerInvariant();

        _projects[project.Id] = project;
        _members[ownerMember.Id] = ownerMember;
        return Task.FromResult(project);
    }

    public Task<ProjectEntity?> GetByIdAsync(Guid projectId, CancellationToken cancellationToken = default)
    {
        _projects.TryGetValue(projectId, out var project);
        return Task.FromResult(project);
    }

    public Task<ProjectEntity?> GetByRepositoryNameAsync(string repositoryName, CancellationToken cancellationToken = default)
        => Task.FromResult(_projects.Values.FirstOrDefault(p =>
            string.Equals(p.RepositoryName, repositoryName.Trim(), StringComparison.OrdinalIgnoreCase)));

    public Task<ProjectEntity?> GetByInviteCodeAsync(string inviteCode, CancellationToken cancellationToken = default)
    {
        var normalized = inviteCode.Trim();
        var project = _projects.Values.FirstOrDefault(p =>
            string.Equals(p.InviteCode, normalized, StringComparison.OrdinalIgnoreCase));
        return Task.FromResult(project);
    }

    public Task<List<(ProjectEntity Project, ProjectMemberEntity? Membership, int MemberCount)>> GetProjectsForDeveloperAsync(
        Guid developerId,
        string email,
        CancellationToken cancellationToken = default)
    {
        var normalizedEmail = email.Trim().ToLowerInvariant();
        var myMemberships = _members.Values
            .Where(m => string.Equals(m.Status, "Active", StringComparison.OrdinalIgnoreCase)
                        && (m.DeveloperId == developerId
                            || string.Equals(m.Email, normalizedEmail, StringComparison.OrdinalIgnoreCase)))
            .ToList();

        var projectIds = myMemberships.Select(m => m.ProjectId).Distinct().ToHashSet();

        var results = _projects.Values
            .Where(p => projectIds.Contains(p.Id))
            .OrderByDescending(p => p.CreatedAtUtc)
            .Select(p => (
                Project: p,
                Membership: myMemberships.FirstOrDefault(m => m.ProjectId == p.Id),
                MemberCount: _members.Values.Count(m => m.ProjectId == p.Id)))
            .ToList();

        return Task.FromResult(results);
    }

    public Task<List<(ProjectEntity Project, int MemberCount)>> GetAllProjectsWithMemberCountsAsync(
        CancellationToken cancellationToken = default)
    {
        var results = _projects.Values
            .OrderByDescending(p => p.CreatedAtUtc)
            .Select(p => (
                Project: p,
                MemberCount: _members.Values.Count(m => m.ProjectId == p.Id)))
            .ToList();

        return Task.FromResult(results);
    }

    public Task<Dictionary<string, int>> GetProjectCountsByEmailAsync(
        CancellationToken cancellationToken = default)
    {
        var counts = _members.Values
            .GroupBy(m => m.Email.Trim().ToLowerInvariant(), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(
                g => g.Key,
                g => g.Select(m => m.ProjectId).Distinct().Count(),
                StringComparer.OrdinalIgnoreCase);

        return Task.FromResult(counts);
    }

    public Task<List<ProjectMemberEntity>> GetMembersAsync(Guid projectId, CancellationToken cancellationToken = default)
    {
        var list = _members.Values
            .Where(m => m.ProjectId == projectId)
            .OrderBy(m => m.JoinedAtUtc)
            .ToList();
        return Task.FromResult(list);
    }

    public Task<ProjectMemberEntity> UpsertMemberAsync(
        ProjectMemberEntity member,
        CancellationToken cancellationToken = default)
    {
        var normalizedEmail = member.Email.Trim().ToLowerInvariant();
        var existing = _members.Values.FirstOrDefault(m =>
            m.ProjectId == member.ProjectId &&
            string.Equals(m.Email, normalizedEmail, StringComparison.OrdinalIgnoreCase));

        if (existing is not null)
        {
            if (member.DeveloperId.HasValue)
                existing.DeveloperId = member.DeveloperId;
            if (!string.IsNullOrWhiteSpace(member.DisplayName))
                existing.DisplayName = member.DisplayName.Trim();
            existing.Role = member.Role;
            existing.Status = member.Status;
            return Task.FromResult(existing);
        }

        if (member.Id == Guid.Empty)
            member.Id = Guid.NewGuid();
        member.Email = normalizedEmail;
        _members[member.Id] = member;
        return Task.FromResult(member);
    }

    public Task<bool> RemoveMemberAsync(Guid projectId, Guid memberId, CancellationToken cancellationToken = default)
    {
        if (_members.TryGetValue(memberId, out var member) && member.ProjectId == projectId)
            return Task.FromResult(_members.TryRemove(memberId, out _));

        return Task.FromResult(false);
    }

    public Task<ProjectEntity?> UpdateInviteCodeAsync(
        Guid projectId,
        string newInviteCode,
        CancellationToken cancellationToken = default)
    {
        if (!_projects.TryGetValue(projectId, out var project))
            return Task.FromResult<ProjectEntity?>(null);

        project.InviteCode = newInviteCode;
        return Task.FromResult<ProjectEntity?>(project);
    }

    public Task LinkPendingInvitesAsync(
        Guid developerId,
        string email,
        string? displayName,
        CancellationToken cancellationToken = default)
    {
        var normalizedEmail = email.Trim().ToLowerInvariant();
        foreach (var member in _members.Values)
        {
            if (string.Equals(member.Email, normalizedEmail, StringComparison.OrdinalIgnoreCase)
                && (member.DeveloperId is null || member.Status == "Invited"))
            {
                member.DeveloperId = developerId;
                member.Status = "Active";
                if (string.IsNullOrWhiteSpace(member.DisplayName) && !string.IsNullOrWhiteSpace(displayName))
                    member.DisplayName = displayName.Trim();
            }
        }

        return Task.CompletedTask;
    }

    public Task<ProjectEntity?> UpdateAzureDevOpsConfigAsync(
        Guid projectId,
        string? orgUrl,
        string? azProject,
        string? azRepo,
        string? pat,
        DateTime? lastSyncedAtUtc,
        CancellationToken cancellationToken = default)
    {
        if (!_projects.TryGetValue(projectId, out var project))
            return Task.FromResult<ProjectEntity?>(null);

        if (orgUrl is not null) project.AzureDevOpsOrgUrl = orgUrl;
        if (azProject is not null) project.AzureDevOpsProject = azProject;
        if (azRepo is not null) project.AzureDevOpsRepository = azRepo;
        if (!string.IsNullOrWhiteSpace(pat)) project.AzureDevOpsPat = pat;
        if (lastSyncedAtUtc.HasValue) project.LastDevOpsSyncAtUtc = lastSyncedAtUtc;

        return Task.FromResult<ProjectEntity?>(project);
    }
}
