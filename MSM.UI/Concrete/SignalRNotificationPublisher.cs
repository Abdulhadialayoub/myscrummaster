using Microsoft.AspNetCore.SignalR;
using MSM.BL.Abstract;
using MSM.COMMON.Dtos;
using MSM.UI.Hubs;

namespace MSM.UI.Concrete;

public class SignalRNotificationPublisher(IHubContext<ProjectBrainHub> hubContext) : IBrainNotificationPublisher
{
    public Task PublishActivityUpdatedAsync(DeveloperActivitySummaryDto activity, CancellationToken cancellationToken = default)
    {
        var group = ProjectBrainHub.NormalizeGroupName(activity.RepositoryName);
        return hubContext.Clients.Group(group).SendAsync("ActivityUpdated", activity, cancellationToken);
    }

    public Task PublishTaskClaimedAsync(TaskClaimResponseDto claim, CancellationToken cancellationToken = default)
    {
        var group = ProjectBrainHub.NormalizeGroupName(claim.RepositoryName);
        return hubContext.Clients.Group(group).SendAsync("TaskClaimed", claim, cancellationToken);
    }

    public Task PublishDevOpsEventAsync(ContextItemDto item, string repositoryName, CancellationToken cancellationToken = default)
    {
        var group = ProjectBrainHub.NormalizeGroupName(repositoryName);
        return hubContext.Clients.Group(group).SendAsync("DevOpsEventReceived", item, cancellationToken);
    }

    public Task PublishPlanItemUpdatedAsync(PlanItemDto item, CancellationToken cancellationToken = default)
    {
        var group = ProjectBrainHub.NormalizeGroupName(item.RepositoryName);
        return hubContext.Clients.Group(group).SendAsync("PlanItemUpdated", item, cancellationToken);
    }

    public Task PublishMemberJoinedAsync(ProjectMemberEventDto memberEvent, CancellationToken cancellationToken = default)
    {
        var group = ProjectBrainHub.NormalizeGroupName(memberEvent.RepositoryName);
        return hubContext.Clients.Group(group).SendAsync("MemberJoined", memberEvent, cancellationToken);
    }
}
