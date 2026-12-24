using MSM.DAL.Entities;

namespace MSM.DAL.Abstract;

public interface IProjectMessageRepository
{
    Task AddAsync(ProjectMessageEntity entity, CancellationToken cancellationToken = default);

    /// <summary>The newest messages of the team chat (planItemId is null) or of one task, oldest first.</summary>
    Task<List<ProjectMessageEntity>> GetLatestAsync(
        Guid projectId,
        Guid? planItemId,
        int limit,
        CancellationToken cancellationToken = default);
}
