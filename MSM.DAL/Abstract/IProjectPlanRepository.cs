using MSM.DAL.Entities;

namespace MSM.DAL.Abstract;

public interface IProjectPlanRepository
{
    Task<ProjectPlanItemEntity> AddAsync(ProjectPlanItemEntity entity, CancellationToken cancellationToken = default);
    Task AddRangeAsync(IEnumerable<ProjectPlanItemEntity> entities, CancellationToken cancellationToken = default);
    Task<List<ProjectPlanItemEntity>> GetByProjectAsync(Guid projectId, CancellationToken cancellationToken = default);
    Task<List<ProjectPlanItemEntity>> GetByRepositoryAsync(string repositoryName, CancellationToken cancellationToken = default);
    Task<ProjectPlanItemEntity?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<ProjectPlanItemEntity?> UpdateAsync(ProjectPlanItemEntity entity, CancellationToken cancellationToken = default);
    Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken = default);
}
