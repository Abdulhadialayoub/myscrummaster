using System.Text.Json;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using MSM.CLI.Config;
using MSM.COMMON.Dtos;

namespace MSM.TRAY.Concrete;

/// <summary>Listens to the server's live hub. Most events only say that something changed; the tray then reloads its data.</summary>
internal sealed class LiveUpdatesClient : IAsyncDisposable
{
    private readonly HubConnection _connection;
    private readonly HashSet<string> _joined = new(StringComparer.OrdinalIgnoreCase);

    /// <param name="onChanged">True when the project plan changed.</param>
    /// <remarks>All callbacks run on a background thread.</remarks>
    public LiveUpdatesClient(
        CliConfig config,
        Action<bool> onChanged,
        Action<TaskAssignedDto> onTaskAssigned,
        Action<ProjectMessageDto> onMessage,
        Action<ProjectMemberLeftDto> onMemberLeft)
    {
        _connection = new HubConnectionBuilder()
            .WithUrl($"{config.ServerUrl.TrimEnd('/')}/hubs/team", options =>
            {
                if (!string.IsNullOrWhiteSpace(config.PersonalAccessToken))
                    options.AccessTokenProvider = () => Task.FromResult<string?>(config.PersonalAccessToken.Trim());
                else if (!string.IsNullOrWhiteSpace(config.ApiKey))
                    options.Headers.Add("X-MSM-Api-Key", config.ApiKey.Trim());
            })
            .WithAutomaticReconnect()
            .Build();

        _connection.On<JsonElement>("ActivityUpdated", _ => onChanged(false));
        _connection.On<JsonElement>("TaskClaimed", _ => onChanged(false));
        _connection.On<JsonElement>("PlanItemUpdated", _ => onChanged(true));
        _connection.On("TaskAssigned", onTaskAssigned);
        _connection.On("MessagePosted", onMessage);
        _connection.On<ProjectMemberLeftDto>("MemberLeft", left =>
        {
            // The server took a person who left out of the group, so joining the project again must join it again.
            lock (_joined)
                _joined.Remove(left.RepositoryName);
            onMemberLeft(left);
        });
        // The server closes the connection of a disabled account, so the reload finds out at once.
        _connection.Closed += _ =>
        {
            onChanged(true);
            return Task.CompletedTask;
        };
        // A new connection starts outside every group, so the reload that follows must join them again.
        _connection.Reconnected += _ =>
        {
            lock (_joined)
                _joined.Clear();
            onChanged(true);
            return Task.CompletedTask;
        };
    }

    public bool IsConnected => _connection.State == HubConnectionState.Connected;

    public async Task EnsureJoinedAsync(IEnumerable<string> repositories, CancellationToken cancellationToken = default)
    {
        if (_connection.State == HubConnectionState.Disconnected)
        {
            lock (_joined)
                _joined.Clear();
            await _connection.StartAsync(cancellationToken);
        }

        if (!IsConnected)
            return;

        foreach (var repository in repositories)
        {
            lock (_joined)
            {
                if (_joined.Contains(repository))
                    continue;
            }

            try
            {
                await _connection.InvokeAsync("JoinRepository", repository, cancellationToken);
            }
            catch (HubException)
            {
                continue; // No access to this repository; the others still get live updates.
            }

            lock (_joined)
                _joined.Add(repository);
        }
    }

    public ValueTask DisposeAsync() => _connection.DisposeAsync();
}
