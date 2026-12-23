using MSM.COMMON.Dtos;

namespace MSM.BL.Abstract;

public interface IBrainNotificationPublisher
{
    Task PublishActivityUpdatedAsync(DeveloperActivitySummaryDto activity, CancellationToken cancellationToken = default);
    Task PublishTaskClaimedAsync(TaskClaimResponseDto claim, CancellationToken cancellationToken = default);
    Task PublishDevOpsEventAsync(ContextItemDto item, string repositoryName, CancellationToken cancellationToken = default);
    Task PublishPlanItemUpdatedAsync(PlanItemDto item, CancellationToken cancellationToken = default);
    Task PublishMemberJoinedAsync(ProjectMemberEventDto memberEvent, CancellationToken cancellationToken = default);
}
