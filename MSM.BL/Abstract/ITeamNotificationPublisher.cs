using MSM.COMMON.Dtos;

namespace MSM.BL.Abstract;

public interface ITeamNotificationPublisher
{
    Task PublishActivityUpdatedAsync(DeveloperActivitySummaryDto activity, CancellationToken cancellationToken = default);
    Task PublishTaskClaimedAsync(TaskClaimResponseDto claim, CancellationToken cancellationToken = default);
    Task PublishDevOpsEventAsync(ContextItemDto item, string repositoryName, CancellationToken cancellationToken = default);
    Task PublishPlanItemUpdatedAsync(PlanItemDto item, CancellationToken cancellationToken = default);
    Task PublishMemberJoinedAsync(ProjectMemberEventDto memberEvent, CancellationToken cancellationToken = default);
    Task PublishMemberLeftAsync(ProjectMemberLeftDto memberLeft, IReadOnlyCollection<Guid> remainingMemberIds, CancellationToken cancellationToken = default);
    Task PublishTaskAssignedAsync(TaskAssignedDto assignment, Guid assigneeId, CancellationToken cancellationToken = default);
    Task PublishMessagePostedAsync(ProjectMessageDto message, IReadOnlyCollection<Guid> readerIds, CancellationToken cancellationToken = default);
    Task PublishDiagramsChangedAsync(Guid projectId, string repositoryName, CancellationToken cancellationToken = default);
}
