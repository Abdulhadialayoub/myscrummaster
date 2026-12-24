using Microsoft.EntityFrameworkCore;
using MSM.DAL.Abstract;
using MSM.DAL.Entities;

namespace MSM.DAL.Concrete;

public class ProjectPlanRepository(MsmDbContext dbContext) : IProjectPlanRepository
{
    public async Task<ProjectPlanItemEntity> AddAsync(
        ProjectPlanItemEntity entity,
        CancellationToken cancellationToken = default)
    {
        if (entity.Id == Guid.Empty)
            entity.Id = Guid.NewGuid();

        dbContext.ProjectPlanItems.Add(entity);
        await dbContext.SaveChangesAsync(cancellationToken);
        return entity;
    }

    public async Task AddRangeAsync(
        IEnumerable<ProjectPlanItemEntity> entities,
        CancellationToken cancellationToken = default)
    {
        dbContext.ProjectPlanItems.AddRange(entities);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public Task<List<ProjectPlanItemEntity>> GetByProjectAsync(Guid projectId, CancellationToken cancellationToken = default)
        => dbContext.ProjectPlanItems
            .AsNoTracking()
            .Where(i => i.ProjectId == projectId)
            .OrderBy(i => i.Status)
            .ThenByDescending(i => i.UpdatedAtUtc)
            .ToListAsync(cancellationToken);

    public Task<List<ProjectPlanItemEntity>> GetByRepositoryAsync(string repositoryName, CancellationToken cancellationToken = default)
    {
        var normalized = repositoryName.Trim().ToLowerInvariant();
        return dbContext.ProjectPlanItems
            .AsNoTracking()
            .Where(i => i.RepositoryName.ToLower() == normalized)
            .OrderBy(i => i.Status)
            .ThenByDescending(i => i.UpdatedAtUtc)
            .ToListAsync(cancellationToken);
    }

    public Task<ProjectPlanItemEntity?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
        => dbContext.ProjectPlanItems.AsNoTracking().FirstOrDefaultAsync(i => i.Id == id, cancellationToken);

    public async Task<ProjectPlanItemEntity?> UpdateAsync(
        ProjectPlanItemEntity entity,
        CancellationToken cancellationToken = default)
    {
        var existing = await dbContext.ProjectPlanItems.FirstOrDefaultAsync(i => i.Id == entity.Id, cancellationToken);
        if (existing is null)
            return null;

        existing.Title = entity.Title;
        existing.Description = entity.Description;
        existing.AcceptanceCriteria = entity.AcceptanceCriteria;
        existing.Milestone = entity.Milestone;
        existing.Section = entity.Section;
        existing.Status = entity.Status;
        existing.Priority = entity.Priority;
        existing.AssigneeEmail = entity.AssigneeEmail;
        existing.AssigneeName = entity.AssigneeName;
        existing.LinkedBranch = entity.LinkedBranch;
        existing.LinkedPrUrl = entity.LinkedPrUrl;
        existing.TargetFilesJson = entity.TargetFilesJson;
        existing.UpdatedAtUtc = entity.UpdatedAtUtc;
        existing.UpdatedByEmail = entity.UpdatedByEmail;

        await dbContext.SaveChangesAsync(cancellationToken);
        return existing;
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var existing = await dbContext.ProjectPlanItems.FirstOrDefaultAsync(i => i.Id == id, cancellationToken);
        if (existing is null)
            return false;

        await dbContext.ProjectMessages
            .Where(m => m.ProjectId == existing.ProjectId && m.PlanItemId == id)
            .ExecuteDeleteAsync(cancellationToken);
        dbContext.ProjectPlanItems.Remove(existing);
        await dbContext.SaveChangesAsync(cancellationToken);
        return true;
    }
}
