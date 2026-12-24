using Microsoft.EntityFrameworkCore;
using MSM.DAL.Abstract;
using MSM.DAL.Entities;

namespace MSM.DAL.Concrete;

public class ProjectMessageRepository(MsmDbContext dbContext) : IProjectMessageRepository
{
    public async Task AddAsync(ProjectMessageEntity entity, CancellationToken cancellationToken = default)
    {
        dbContext.ProjectMessages.Add(entity);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<List<ProjectMessageEntity>> GetLatestAsync(
        Guid projectId,
        Guid? planItemId,
        int limit,
        CancellationToken cancellationToken = default)
    {
        var newest = await dbContext.ProjectMessages
            .AsNoTracking()
            .Where(m => m.ProjectId == projectId && m.PlanItemId == planItemId)
            .OrderByDescending(m => m.CreatedAtUtc)
            .Take(limit)
            .ToListAsync(cancellationToken);
        newest.Reverse();
        return newest;
    }
}
