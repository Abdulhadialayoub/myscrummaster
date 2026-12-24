using Microsoft.EntityFrameworkCore;
using MSM.DAL.Abstract;
using MSM.DAL.Entities;

namespace MSM.DAL.Concrete;

public class ProjectDiagramRepository(MsmDbContext dbContext) : IProjectDiagramRepository
{
    public Task<List<ProjectDiagramEntity>> GetByProjectAsync(Guid projectId, CancellationToken cancellationToken = default)
        => dbContext.ProjectDiagrams
            .AsNoTracking()
            .Where(d => d.ProjectId == projectId)
            .OrderBy(d => d.Title)
            .ToListAsync(cancellationToken);

    public async Task SaveAsync(ProjectDiagramEntity entity, CancellationToken cancellationToken = default)
    {
        var existing = await dbContext.ProjectDiagrams.FirstOrDefaultAsync(d => d.Id == entity.Id, cancellationToken);
        if (existing is null)
            dbContext.ProjectDiagrams.Add(entity);
        else
            dbContext.Entry(existing).CurrentValues.SetValues(entity);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<bool> DeleteAsync(Guid projectId, Guid id, CancellationToken cancellationToken = default)
        => await dbContext.ProjectDiagrams
            .Where(d => d.ProjectId == projectId && d.Id == id)
            .ExecuteDeleteAsync(cancellationToken) > 0;
}
