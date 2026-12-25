using System.Collections.Concurrent;
using Microsoft.Extensions.Options;
using MSM.BL.Helpers;
using MSM.BL.Options;
using MSM.COMMON.Dtos;

using MSM.BL.Abstract;

namespace MSM.BL.Concrete;

public class InMemoryActiveWorkStore(
    IOptions<MsmOptions> options,
    TimeProvider timeProvider) : IActiveWorkStore
{
    private readonly ConcurrentDictionary<string, StoredDeveloperState> _states = new(StringComparer.OrdinalIgnoreCase);
    private readonly MsmOptions _options = options.Value;

    public Task<DeveloperActivitySummaryDto> RecordHeartbeatAsync(
        DeveloperHeartbeatDto heartbeat,
        CancellationToken cancellationToken = default)
    {
        var utcNow = timeProvider.GetUtcNow().UtcDateTime;
        var key = StoredDeveloperState.BuildKey(heartbeat.RepositoryName, heartbeat.DeveloperEmail);
        var normalizedFiles = heartbeat.ModifiedFiles
            .Select(f => f with { RelativePath = PathAndTextHelper.NormalizePath(f.RelativePath) })
            .Where(f => !string.IsNullOrWhiteSpace(f.RelativePath))
            .ToList();

        var clampedTimestamp = StoredDeveloperState.ClampHeartbeatUtc(heartbeat.TimestampUtc, utcNow);
        var state = _states.AddOrUpdate(
            key,
            _ => new StoredDeveloperState
            {
                DeveloperEmail = heartbeat.DeveloperEmail.Trim().ToLowerInvariant(),
                DeveloperName = string.IsNullOrWhiteSpace(heartbeat.DeveloperName) ? null : heartbeat.DeveloperName.Trim(),
                RepositoryName = heartbeat.RepositoryName.Trim(),
                ActiveBranch = heartbeat.ActiveBranch.Trim(),
                ModifiedFiles = normalizedFiles,
                LastHeartbeatUtc = clampedTimestamp,
                Agents = StoredDeveloperState.UpdateAgents([], heartbeat.Agent, utcNow)
            },
            (_, existing) => new StoredDeveloperState
            {
                DeveloperEmail = existing.DeveloperEmail,
                DeveloperName = !string.IsNullOrWhiteSpace(heartbeat.DeveloperName)
                    ? heartbeat.DeveloperName.Trim()
                    : existing.DeveloperName,
                RepositoryName = existing.RepositoryName,
                ActiveBranch = heartbeat.ActiveBranch.Trim(),
                ModifiedFiles = normalizedFiles,
                ClaimedTaskSummary = existing.ClaimedTaskSummary,
                PlannedFiles = existing.PlannedFiles,
                ClaimExpiresAtUtc = existing.ClaimExpiresAtUtc,
                LastHeartbeatUtc = clampedTimestamp,
                Agents = StoredDeveloperState.UpdateAgents(existing.Agents, heartbeat.Agent, utcNow)
            });

        return Task.FromResult(state.ToSummary(utcNow, _options));
    }

    public Task<DeveloperActivitySummaryDto> RecordTaskClaimAsync(
        TaskClaimResponseDto claim,
        CancellationToken cancellationToken = default)
    {
        var utcNow = timeProvider.GetUtcNow().UtcDateTime;
        var key = StoredDeveloperState.BuildKey(claim.RepositoryName, claim.DeveloperEmail);
        var normalizedFiles = claim.PlannedFiles
            .Select(PathAndTextHelper.NormalizePath)
            .Where(f => !string.IsNullOrWhiteSpace(f))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var state = _states.AddOrUpdate(
            key,
            _ => new StoredDeveloperState
            {
                DeveloperEmail = claim.DeveloperEmail.Trim().ToLowerInvariant(),
                DeveloperName = string.IsNullOrWhiteSpace(claim.DeveloperName) ? null : claim.DeveloperName.Trim(),
                RepositoryName = claim.RepositoryName.Trim(),
                ActiveBranch = claim.ActiveBranch.Trim(),
                ClaimedTaskSummary = claim.Summary.Trim(),
                PlannedFiles = normalizedFiles,
                ClaimExpiresAtUtc = claim.ExpiresAtUtc,
                LastHeartbeatUtc = utcNow
            },
            (_, existing) => new StoredDeveloperState
            {
                DeveloperEmail = existing.DeveloperEmail,
                DeveloperName = !string.IsNullOrWhiteSpace(claim.DeveloperName)
                    ? claim.DeveloperName.Trim()
                    : existing.DeveloperName,
                RepositoryName = existing.RepositoryName,
                ActiveBranch = !string.IsNullOrWhiteSpace(claim.ActiveBranch)
                    ? claim.ActiveBranch.Trim()
                    : existing.ActiveBranch,
                ModifiedFiles = existing.ModifiedFiles,
                ClaimedTaskSummary = claim.Summary.Trim(),
                PlannedFiles = normalizedFiles,
                ClaimExpiresAtUtc = claim.ExpiresAtUtc,
                LastHeartbeatUtc = utcNow,
                Agents = existing.Agents
            });

        return Task.FromResult(state.ToSummary(utcNow, _options));
    }

    public Task<List<DeveloperActivitySummaryDto>> GetActiveWorkAsync(
        string? repositoryName = null,
        string? branch = null,
        CancellationToken cancellationToken = default)
    {
        var utcNow = timeProvider.GetUtcNow().UtcDateTime;
        var expirationCutoff = utcNow - TimeSpan.FromHours(_options.StaleExpirationHours);

        var results = new List<DeveloperActivitySummaryDto>();
        foreach (var (key, state) in _states)
        {
            if (state.LastHeartbeatUtc < expirationCutoff)
            {
                _states.TryRemove(key, out _);
                continue;
            }

            if (state.Matches(repositoryName, branch))
                results.Add(state.ToSummary(utcNow, _options));
        }

        return Task.FromResult(
            results.OrderBy(r => r.Status)
                .ThenByDescending(r => r.LastHeartbeatUtc)
                .ToList());
    }

    public Task<DeveloperActivitySummaryDto?> GetDeveloperActivityAsync(
        string repositoryName,
        string developerEmail,
        CancellationToken cancellationToken = default)
    {
        var utcNow = timeProvider.GetUtcNow().UtcDateTime;
        var key = StoredDeveloperState.BuildKey(repositoryName, developerEmail);
        if (_states.TryGetValue(key, out var state))
        {
            if (state.LastHeartbeatUtc >= utcNow - TimeSpan.FromHours(_options.StaleExpirationHours))
                return Task.FromResult<DeveloperActivitySummaryDto?>(state.ToSummary(utcNow, _options));

            _states.TryRemove(key, out _);
        }

        return Task.FromResult<DeveloperActivitySummaryDto?>(null);
    }

    public Task RemoveDeveloperAsync(string repositoryName, string developerEmail, CancellationToken cancellationToken = default)
    {
        _states.TryRemove(StoredDeveloperState.BuildKey(repositoryName, developerEmail), out _);
        return Task.CompletedTask;
    }

    public Task RemoveRepositoryAsync(string repositoryName, CancellationToken cancellationToken = default)
    {
        foreach (var (key, state) in _states)
        {
            if (string.Equals(state.RepositoryName, repositoryName.Trim(), StringComparison.OrdinalIgnoreCase))
                _states.TryRemove(key, out _);
        }

        return Task.CompletedTask;
    }
}
