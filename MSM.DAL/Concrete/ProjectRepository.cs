using Microsoft.EntityFrameworkCore;
using MSM.DAL.Abstract;
using MSM.DAL.Entities;

namespace MSM.DAL.Concrete;

public class ProjectRepository(MsmDbContext dbContext) : IProjectRepository
{
    public async Task<ProjectEntity> CreateProjectAsync(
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

        dbContext.Projects.Add(project);
        dbContext.ProjectMembers.Add(ownerMember);
        await dbContext.SaveChangesAsync(cancellationToken);
        return project;
    }

    public Task<ProjectEntity?> GetByIdAsync(Guid projectId, CancellationToken cancellationToken = default)
        => dbContext.Projects.AsNoTracking().FirstOrDefaultAsync(p => p.Id == projectId, cancellationToken);

    public Task<ProjectEntity?> GetByRepositoryNameAsync(string repositoryName, CancellationToken cancellationToken = default)
    {
        var normalized = repositoryName.Trim().ToUpperInvariant();
        return dbContext.Projects
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.RepositoryName.ToUpper() == normalized, cancellationToken);
    }

    public Task<ProjectEntity?> GetByInviteCodeAsync(string inviteCode, CancellationToken cancellationToken = default)
    {
        var normalizedCode = inviteCode.Trim().ToUpperInvariant();
        return dbContext.Projects
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.InviteCode.ToUpper() == normalizedCode, cancellationToken);
    }

    public async Task<List<(ProjectEntity Project, ProjectMemberEntity? Membership, int MemberCount)>> GetProjectsForDeveloperAsync(
        Guid developerId,
        string email,
        CancellationToken cancellationToken = default)
    {
        var normalizedEmail = email.Trim().ToLowerInvariant();

        var myMemberships = await dbContext.ProjectMembers
            .AsNoTracking()
            .Where(m => m.Status == "Active" && (m.DeveloperId == developerId || m.Email == normalizedEmail))
            .ToListAsync(cancellationToken);

        var projectIds = myMemberships.Select(m => m.ProjectId).Distinct().ToList();
        if (projectIds.Count == 0)
            return [];

        var projects = await dbContext.Projects
            .AsNoTracking()
            .Where(p => projectIds.Contains(p.Id))
            .OrderByDescending(p => p.CreatedAtUtc)
            .ToListAsync(cancellationToken);

        var counts = await dbContext.ProjectMembers
            .AsNoTracking()
            .Where(m => projectIds.Contains(m.ProjectId))
            .GroupBy(m => m.ProjectId)
            .Select(g => new { ProjectId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.ProjectId, x => x.Count, cancellationToken);

        return projects
            .Select(p => (
                Project: p,
                Membership: myMemberships.FirstOrDefault(m => m.ProjectId == p.Id),
                MemberCount: counts.GetValueOrDefault(p.Id, 0)))
            .ToList();
    }

    public async Task<List<(ProjectEntity Project, int MemberCount)>> GetAllProjectsWithMemberCountsAsync(
        CancellationToken cancellationToken = default)
    {
        var projects = await dbContext.Projects
            .AsNoTracking()
            .OrderByDescending(p => p.CreatedAtUtc)
            .ToListAsync(cancellationToken);

        var counts = await dbContext.ProjectMembers
            .AsNoTracking()
            .GroupBy(m => m.ProjectId)
            .Select(g => new { ProjectId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.ProjectId, x => x.Count, cancellationToken);

        return projects
            .Select(p => (Project: p, MemberCount: counts.GetValueOrDefault(p.Id, 0)))
            .ToList();
    }

    public async Task<Dictionary<string, int>> GetProjectCountsByEmailAsync(
        CancellationToken cancellationToken = default)
    {
        var rows = await dbContext.ProjectMembers
            .AsNoTracking()
            .GroupBy(m => m.Email)
            .Select(g => new { Email = g.Key, Count = g.Select(x => x.ProjectId).Distinct().Count() })
            .ToListAsync(cancellationToken);

        var result = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in rows)
        {
            var normalized = row.Email.Trim().ToLowerInvariant();
            result[normalized] = result.GetValueOrDefault(normalized) + row.Count;
        }
        return result;
    }

    public Task<List<ProjectMemberEntity>> GetMembersAsync(Guid projectId, CancellationToken cancellationToken = default)
        => dbContext.ProjectMembers
            .AsNoTracking()
            .Where(m => m.ProjectId == projectId)
            .OrderBy(m => m.JoinedAtUtc)
            .ToListAsync(cancellationToken);

    public async Task<ProjectMemberEntity> UpsertMemberAsync(
        ProjectMemberEntity member,
        CancellationToken cancellationToken = default)
    {
        var normalizedEmail = member.Email.Trim().ToLowerInvariant();
        var existing = await dbContext.ProjectMembers
            .FirstOrDefaultAsync(m => m.ProjectId == member.ProjectId && m.Email == normalizedEmail, cancellationToken);

        if (existing is not null)
        {
            if (member.DeveloperId.HasValue)
                existing.DeveloperId = member.DeveloperId;
            if (!string.IsNullOrWhiteSpace(member.DisplayName))
                existing.DisplayName = member.DisplayName.Trim();
            existing.Role = member.Role;
            existing.Status = member.Status;
            await dbContext.SaveChangesAsync(cancellationToken);
            return existing;
        }

        if (member.Id == Guid.Empty)
            member.Id = Guid.NewGuid();
        member.Email = normalizedEmail;

        dbContext.ProjectMembers.Add(member);
        await dbContext.SaveChangesAsync(cancellationToken);
        return member;
    }

    public async Task<bool> RemoveMemberAsync(Guid projectId, Guid memberId, CancellationToken cancellationToken = default)
    {
        var member = await dbContext.ProjectMembers
            .FirstOrDefaultAsync(m => m.ProjectId == projectId && m.Id == memberId, cancellationToken);

        if (member is null)
            return false;

        dbContext.ProjectMembers.Remove(member);
        await dbContext.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<ProjectEntity?> UpdateInviteCodeAsync(
        Guid projectId,
        string newInviteCode,
        CancellationToken cancellationToken = default)
    {
        var project = await dbContext.Projects.FirstOrDefaultAsync(p => p.Id == projectId, cancellationToken);
        if (project is null)
            return null;

        project.InviteCode = newInviteCode;
        await dbContext.SaveChangesAsync(cancellationToken);
        return project;
    }

    public async Task DeleteProjectAsync(ProjectEntity project, CancellationToken cancellationToken = default)
    {
        var repository = project.RepositoryName.Trim().ToUpperInvariant();

        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        await dbContext.ProjectDiagrams.Where(d => d.ProjectId == project.Id).ExecuteDeleteAsync(cancellationToken);
        await dbContext.ProjectMessages.Where(m => m.ProjectId == project.Id).ExecuteDeleteAsync(cancellationToken);
        await dbContext.ProjectPlanItems.Where(i => i.ProjectId == project.Id).ExecuteDeleteAsync(cancellationToken);
        await dbContext.TaskClaims.Where(c => c.RepositoryName.ToUpper() == repository).ExecuteDeleteAsync(cancellationToken);
        await dbContext.RepositoryActivityEvents.Where(e => e.RepositoryName.ToUpper() == repository).ExecuteDeleteAsync(cancellationToken);
        await dbContext.ArchitecturalMemories.Where(a => a.RepositoryName.ToUpper() == repository).ExecuteDeleteAsync(cancellationToken);
        await dbContext.ProjectMembers.Where(m => m.ProjectId == project.Id).ExecuteDeleteAsync(cancellationToken);
        await dbContext.Projects.Where(p => p.Id == project.Id).ExecuteDeleteAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task<ProjectEntity?> UpdateAzureDevOpsConfigAsync(
        Guid projectId,
        string? orgUrl,
        string? azProject,
        string? azRepo,
        string? pat,
        DateTime? lastSyncedAtUtc,
        CancellationToken cancellationToken = default)
    {
        var project = await dbContext.Projects.FirstOrDefaultAsync(p => p.Id == projectId, cancellationToken);
        if (project is null)
            return null;

        if (orgUrl is not null) project.AzureDevOpsOrgUrl = orgUrl;
        if (azProject is not null) project.AzureDevOpsProject = azProject;
        if (azRepo is not null) project.AzureDevOpsRepository = azRepo;
        if (!string.IsNullOrWhiteSpace(pat)) project.AzureDevOpsPat = pat;
        if (lastSyncedAtUtc.HasValue) project.LastDevOpsSyncAtUtc = lastSyncedAtUtc;

        await dbContext.SaveChangesAsync(cancellationToken);
        return project;
    }
}
