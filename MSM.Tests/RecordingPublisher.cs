using MSM.BL.Abstract;
using MSM.COMMON.Dtos;

namespace MSM.Tests;

/// <summary>Keeps the live events that a service sends.</summary>
internal sealed class RecordingPublisher : ITeamNotificationPublisher
{
    public List<(TaskAssignedDto Assignment, Guid AssigneeId)> Assignments { get; } = [];
    public List<(ProjectMessageDto Message, IReadOnlyCollection<Guid> Readers)> Messages { get; } = [];
    public List<(ProjectMemberLeftDto Event, IReadOnlyCollection<Guid> Remaining)> Departures { get; } = [];

    public Task PublishTaskAssignedAsync(TaskAssignedDto assignment, Guid assigneeId, CancellationToken cancellationToken = default)
    {
        Assignments.Add((assignment, assigneeId));
        return Task.CompletedTask;
    }

    public Task PublishMessagePostedAsync(ProjectMessageDto message, IReadOnlyCollection<Guid> readerIds, CancellationToken cancellationToken = default)
    {
        Messages.Add((message, readerIds));
        return Task.CompletedTask;
    }

    public Task PublishMemberLeftAsync(ProjectMemberLeftDto memberLeft, IReadOnlyCollection<Guid> remainingMemberIds, CancellationToken cancellationToken = default)
    {
        Departures.Add((memberLeft, remainingMemberIds));
        return Task.CompletedTask;
    }

    public Task PublishActivityUpdatedAsync(DeveloperActivitySummaryDto activity, CancellationToken cancellationToken = default) => Task.CompletedTask;
    public Task PublishTaskClaimedAsync(TaskClaimResponseDto claim, CancellationToken cancellationToken = default) => Task.CompletedTask;
    public Task PublishDevOpsEventAsync(ContextItemDto item, string repositoryName, CancellationToken cancellationToken = default) => Task.CompletedTask;
    public Task PublishPlanItemUpdatedAsync(PlanItemDto item, CancellationToken cancellationToken = default) => Task.CompletedTask;
    public Task PublishDiagramsChangedAsync(Guid projectId, string repositoryName, CancellationToken cancellationToken = default) => Task.CompletedTask;
    public Task PublishMemberJoinedAsync(ProjectMemberEventDto memberEvent, CancellationToken cancellationToken = default) => Task.CompletedTask;
}
