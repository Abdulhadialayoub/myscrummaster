using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using MSM.DAL.Abstract;

namespace MSM.UI.Hubs;

[Authorize(Policy = "BrainAccess")]
public class ProjectBrainHub(IProjectRepository projectRepository) : Hub
{
    public static string NormalizeGroupName(string repositoryName)
        => $"repo:{repositoryName.Trim().ToLowerInvariant()}";

    public async Task JoinRepository(string repositoryName)
    {
        if (string.IsNullOrWhiteSpace(repositoryName))
            return;

        var user = Context.User;
        var isPrivileged = user?.Identity?.IsAuthenticated != true
                           || user.IsInRole("Admin")
                           || string.Equals(user.FindFirstValue("auth_method"), "shared_api_key", StringComparison.Ordinal);

        if (!isPrivileged && user is not null)
        {
            _ = Guid.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var userId);
            var email = user.FindFirstValue(ClaimTypes.Email) ?? string.Empty;
            var projects = await projectRepository.GetProjectsForDeveloperAsync(userId, email, Context.ConnectionAborted);
            var allowed = projects.Any(p =>
                string.Equals(p.Project.RepositoryName.Trim(), repositoryName.Trim(), StringComparison.OrdinalIgnoreCase));

            if (!allowed)
                throw new HubException("Access denied for this repository.");
        }

        await Groups.AddToGroupAsync(Context.ConnectionId, NormalizeGroupName(repositoryName), Context.ConnectionAborted);
    }

    public Task LeaveRepository(string repositoryName)
    {
        if (string.IsNullOrWhiteSpace(repositoryName))
            return Task.CompletedTask;

        return Groups.RemoveFromGroupAsync(Context.ConnectionId, NormalizeGroupName(repositoryName));
    }
}
