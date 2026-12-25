using MSM.BL.Abstract;
using MSM.COMMON.Dtos;

namespace MSM.BL.Concrete;

public sealed class NullTeamNotificationPublisher : ITeamNotificationPublisher
{
    public Task PublishActivityUpdatedAsync(DeveloperActivitySummaryDto activity, CancellationToken cancellationToken = default)
        => Task.CompletedTask;

    public Task PublishTaskClaimedAsync(TaskClaimResponseDto claim, CancellationToken cancellationToken = default)
        => Task.CompletedTask;

    public Task PublishDevOpsEventAsync(ContextItemDto item, string repositoryName, CancellationToken cancellationToken = default)
        => Task.CompletedTask;

    public Task PublishPlanItemUpdatedAsync(PlanItemDto item, CancellationToken cancellationToken = default)
        => Task.CompletedTask;

    public Task PublishMemberJoinedAsync(ProjectMemberEventDto memberEvent, CancellationToken cancellationToken = default)
        => Task.CompletedTask;

    public Task PublishMemberLeftAsync(ProjectMemberLeftDto memberLeft, IReadOnlyCollection<Guid> remainingMemberIds, CancellationToken cancellationToken = default)
        => Task.CompletedTask;

    public Task PublishTaskAssignedAsync(TaskAssignedDto assignment, Guid assigneeId, CancellationToken cancellationToken = default)
        => Task.CompletedTask;

    public Task PublishMessagePostedAsync(ProjectMessageDto message, IReadOnlyCollection<Guid> readerIds, CancellationToken cancellationToken = default)
        => Task.CompletedTask;

    public Task PublishDiagramsChangedAsync(Guid projectId, string repositoryName, CancellationToken cancellationToken = default)
        => Task.CompletedTask;
}
