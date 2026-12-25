using Microsoft.AspNetCore.SignalR;
using MSM.BL.Abstract;
using MSM.COMMON.Dtos;
using MSM.UI.Hubs;

namespace MSM.UI.Concrete;

public class SignalRNotificationPublisher(IHubContext<TeamHub> hubContext) : ITeamNotificationPublisher
{
    public Task PublishActivityUpdatedAsync(DeveloperActivitySummaryDto activity, CancellationToken cancellationToken = default)
    {
        var group = TeamHub.NormalizeGroupName(activity.RepositoryName);
        return hubContext.Clients.Group(group).SendAsync("ActivityUpdated", activity, cancellationToken);
    }

    public Task PublishTaskClaimedAsync(TaskClaimResponseDto claim, CancellationToken cancellationToken = default)
    {
        var group = TeamHub.NormalizeGroupName(claim.RepositoryName);
        return hubContext.Clients.Group(group).SendAsync("TaskClaimed", claim, cancellationToken);
    }

    public Task PublishDevOpsEventAsync(ContextItemDto item, string repositoryName, CancellationToken cancellationToken = default)
    {
        var group = TeamHub.NormalizeGroupName(repositoryName);
        return hubContext.Clients.Group(group).SendAsync("DevOpsEventReceived", item, cancellationToken);
    }

    public Task PublishPlanItemUpdatedAsync(PlanItemDto item, CancellationToken cancellationToken = default)
    {
        var group = TeamHub.NormalizeGroupName(item.RepositoryName);
        return hubContext.Clients.Group(group).SendAsync("PlanItemUpdated", item, cancellationToken);
    }

    public Task PublishMemberJoinedAsync(ProjectMemberEventDto memberEvent, CancellationToken cancellationToken = default)
    {
        var group = TeamHub.NormalizeGroupName(memberEvent.RepositoryName);
        return hubContext.Clients.Group(group).SendAsync("MemberJoined", memberEvent, cancellationToken);
    }

    public async Task PublishMemberLeftAsync(ProjectMemberLeftDto memberLeft, IReadOnlyCollection<Guid> remainingMemberIds, CancellationToken cancellationToken = default)
    {
        var receivers = remainingMemberIds.Select(id => id.ToString()).ToList();
        if (memberLeft.Member.DeveloperId is { } developerId)
        {
            foreach (var connectionId in TeamHub.GetConnectionIds(developerId))
                await hubContext.Groups.RemoveFromGroupAsync(connectionId, TeamHub.NormalizeGroupName(memberLeft.RepositoryName), cancellationToken);
            // Their own open pages and apps must drop the project too.
            receivers.Add(developerId.ToString());
        }

        await hubContext.Clients.Users(receivers).SendAsync("MemberLeft", memberLeft, cancellationToken);
    }

    public Task PublishTaskAssignedAsync(TaskAssignedDto assignment, Guid assigneeId, CancellationToken cancellationToken = default)
        => hubContext.Clients.User(assigneeId.ToString()).SendAsync("TaskAssigned", assignment, cancellationToken);

    // Sent to the members themselves: the repository group can still hold people who were removed, and Super Admins.
    public Task PublishMessagePostedAsync(ProjectMessageDto message, IReadOnlyCollection<Guid> readerIds, CancellationToken cancellationToken = default)
        => hubContext.Clients.Users(readerIds.Select(id => id.ToString())).SendAsync("MessagePosted", message, cancellationToken);

    public Task PublishDiagramsChangedAsync(Guid projectId, string repositoryName, CancellationToken cancellationToken = default)
        => hubContext.Clients.Group(TeamHub.NormalizeGroupName(repositoryName)).SendAsync("DiagramsChanged", projectId, cancellationToken);
}
