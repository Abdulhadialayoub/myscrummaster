using System.Collections.Concurrent;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using MSM.DAL.Abstract;

namespace MSM.UI.Hubs;

[Authorize(Policy = "MsmAccess")]
public class TeamHub(IProjectRepository projectRepository) : Hub
{
    // shortcut: knows only this server's connections, use a shared signal when the API runs on more than one server.
    private static readonly ConcurrentDictionary<string, HubCallerContext> Connections = new();

    /// <summary>Closes a user's open live connections. Reconnecting then fails, because access is checked again.</summary>
    public static void DisconnectUser(Guid userId)
    {
        foreach (var connection in GetConnections(userId))
            connection.Abort();
    }

    public static IEnumerable<string> GetConnectionIds(Guid userId) => GetConnections(userId).Select(c => c.ConnectionId);

    private static IEnumerable<HubCallerContext> GetConnections(Guid userId)
        => Connections.Values.Where(c => c.User?.FindFirstValue(ClaimTypes.NameIdentifier) == userId.ToString());

    public override Task OnConnectedAsync()
    {
        Connections[Context.ConnectionId] = Context;
        return base.OnConnectedAsync();
    }

    public override Task OnDisconnectedAsync(Exception? exception)
    {
        Connections.TryRemove(Context.ConnectionId, out _);
        return base.OnDisconnectedAsync(exception);
    }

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
