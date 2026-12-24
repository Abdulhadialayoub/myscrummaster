using System.Collections.Concurrent;
using MSM.DAL.Abstract;
using MSM.DAL.Entities;

namespace MSM.DAL.Concrete.InMemory;

public class InMemoryProjectMessageRepository : IProjectMessageRepository
{
    private readonly ConcurrentQueue<ProjectMessageEntity> _messages = new();

    public Task AddAsync(ProjectMessageEntity entity, CancellationToken cancellationToken = default)
    {
        _messages.Enqueue(entity);
        return Task.CompletedTask;
    }

    public Task<List<ProjectMessageEntity>> GetLatestAsync(
        Guid projectId,
        Guid? planItemId,
        int limit,
        CancellationToken cancellationToken = default)
        => Task.FromResult(_messages
            .Where(m => m.ProjectId == projectId && m.PlanItemId == planItemId)
            .TakeLast(limit)
            .ToList());
}
