using MSM.BL.Abstract;
using MSM.COMMON.Dtos;

namespace MSM.BL.Concrete;

public sealed class NullBrainNotificationPublisher : IBrainNotificationPublisher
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
}
