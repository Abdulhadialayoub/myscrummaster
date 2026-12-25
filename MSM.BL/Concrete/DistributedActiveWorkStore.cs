using System.Collections.Concurrent;
using System.Text.Json;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Options;
using MSM.BL.Abstract;
using MSM.BL.Helpers;
using MSM.BL.Options;
using MSM.COMMON.Dtos;

namespace MSM.BL.Concrete;

// shortcut: locks are in-process; switch IDistributedCache to Redis Sets/Hashes (SADD/HSET) when running 2+ API replicas.
public class DistributedActiveWorkStore(
    IDistributedCache cache,
    IOptions<MsmOptions> options,
    TimeProvider timeProvider) : IActiveWorkStore
{
    private const string IndexKey = "msm:active_work:keys";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly MsmOptions _options = options.Value;
    private readonly SemaphoreSlim _indexLock = new(1, 1);
    private readonly ConcurrentDictionary<string, SemaphoreSlim> _keyLocks = new(StringComparer.OrdinalIgnoreCase);

    public async Task<DeveloperActivitySummaryDto> RecordHeartbeatAsync(
        DeveloperHeartbeatDto heartbeat,
        CancellationToken cancellationToken = default)
    {
        var utcNow = timeProvider.GetUtcNow().UtcDateTime;
        var key = BuildCacheKey(heartbeat.RepositoryName, heartbeat.DeveloperEmail);
        var keyLock = _keyLocks.GetOrAdd(key, _ => new SemaphoreSlim(1, 1));
        await keyLock.WaitAsync(cancellationToken);
        try
        {
            var state = await GetStateAsync(key, cancellationToken) ?? new StoredDeveloperState();
            var normalizedFiles = heartbeat.ModifiedFiles
                .Select(f => f with { RelativePath = PathAndTextHelper.NormalizePath(f.RelativePath) })
                .Where(f => !string.IsNullOrWhiteSpace(f.RelativePath))
                .ToList();

            state.DeveloperEmail = heartbeat.DeveloperEmail.Trim().ToLowerInvariant();
            if (!string.IsNullOrWhiteSpace(heartbeat.DeveloperName))
                state.DeveloperName = heartbeat.DeveloperName.Trim();
            state.RepositoryName = heartbeat.RepositoryName.Trim();
            state.ActiveBranch = heartbeat.ActiveBranch.Trim();
            state.ModifiedFiles = normalizedFiles;
            state.LastHeartbeatUtc = StoredDeveloperState.ClampHeartbeatUtc(heartbeat.TimestampUtc, utcNow);
            state.Agents = StoredDeveloperState.UpdateAgents(state.Agents, heartbeat.Agent, utcNow);

            await SaveStateAsync(key, state, cancellationToken);
            return state.ToSummary(utcNow, _options);
        }
        finally
        {
            keyLock.Release();
        }
    }

    public async Task<DeveloperActivitySummaryDto> RecordTaskClaimAsync(
        TaskClaimResponseDto claim,
        CancellationToken cancellationToken = default)
    {
        var utcNow = timeProvider.GetUtcNow().UtcDateTime;
        var key = BuildCacheKey(claim.RepositoryName, claim.DeveloperEmail);
        var keyLock = _keyLocks.GetOrAdd(key, _ => new SemaphoreSlim(1, 1));
        await keyLock.WaitAsync(cancellationToken);
        try
        {
            var state = await GetStateAsync(key, cancellationToken) ?? new StoredDeveloperState();

            state.DeveloperEmail = claim.DeveloperEmail.Trim().ToLowerInvariant();
            if (!string.IsNullOrWhiteSpace(claim.DeveloperName))
                state.DeveloperName = claim.DeveloperName.Trim();
            state.RepositoryName = claim.RepositoryName.Trim();
            if (!string.IsNullOrWhiteSpace(claim.ActiveBranch))
                state.ActiveBranch = claim.ActiveBranch.Trim();
            state.ClaimedTaskSummary = claim.Summary.Trim();
            state.PlannedFiles = claim.PlannedFiles
                .Select(PathAndTextHelper.NormalizePath)
                .Where(f => !string.IsNullOrWhiteSpace(f))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            state.ClaimExpiresAtUtc = claim.ExpiresAtUtc;
            state.LastHeartbeatUtc = utcNow;

            await SaveStateAsync(key, state, cancellationToken);
            return state.ToSummary(utcNow, _options);
        }
        finally
        {
            keyLock.Release();
        }
    }

    public async Task<List<DeveloperActivitySummaryDto>> GetActiveWorkAsync(
        string? repositoryName = null,
        string? branch = null,
        CancellationToken cancellationToken = default)
    {
        var utcNow = timeProvider.GetUtcNow().UtcDateTime;
        var expirationCutoff = utcNow - TimeSpan.FromHours(_options.StaleExpirationHours);
        var keys = await GetIndexKeysAsync(cancellationToken);
        if (keys.Count == 0)
            return [];

        var fetched = await Task.WhenAll(keys.Select(async key => (Key: key, State: await GetStateAsync(key, cancellationToken))));
        var expiredKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var results = new List<DeveloperActivitySummaryDto>();

        foreach (var (key, state) in fetched)
        {
            if (state is null || state.LastHeartbeatUtc < expirationCutoff)
            {
                expiredKeys.Add(key);
                continue;
            }

            if (state.Matches(repositoryName, branch))
                results.Add(state.ToSummary(utcNow, _options));
        }

        if (expiredKeys.Count > 0)
            await PruneExpiredIndexKeysAsync(expiredKeys, cancellationToken);

        return results
            .OrderBy(r => r.Status)
            .ThenByDescending(r => r.LastHeartbeatUtc)
            .ToList();
    }

    public async Task<DeveloperActivitySummaryDto?> GetDeveloperActivityAsync(
        string repositoryName,
        string developerEmail,
        CancellationToken cancellationToken = default)
    {
        var utcNow = timeProvider.GetUtcNow().UtcDateTime;
        var expirationCutoff = utcNow - TimeSpan.FromHours(_options.StaleExpirationHours);
        var state = await GetStateAsync(BuildCacheKey(repositoryName, developerEmail), cancellationToken);
        return state is not null && state.LastHeartbeatUtc >= expirationCutoff
            ? state.ToSummary(utcNow, _options)
            : null;
    }

    public async Task RemoveDeveloperAsync(string repositoryName, string developerEmail, CancellationToken cancellationToken = default)
    {
        var key = BuildCacheKey(repositoryName, developerEmail);
        await cache.RemoveAsync(key, cancellationToken);
        await PruneExpiredIndexKeysAsync([key], cancellationToken);
    }

    public async Task RemoveRepositoryAsync(string repositoryName, CancellationToken cancellationToken = default)
    {
        var removed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var developer in await GetActiveWorkAsync(repositoryName, null, cancellationToken))
        {
            var key = BuildCacheKey(developer.RepositoryName, developer.DeveloperEmail);
            await cache.RemoveAsync(key, cancellationToken);
            removed.Add(key);
        }

        if (removed.Count > 0)
            await PruneExpiredIndexKeysAsync(removed, cancellationToken);
    }

    private async Task PruneExpiredIndexKeysAsync(HashSet<string> expiredKeys, CancellationToken cancellationToken)
    {
        await _indexLock.WaitAsync(cancellationToken);
        try
        {
            var currentKeys = await GetIndexKeysAsync(cancellationToken);
            var remaining = currentKeys.Where(k => !expiredKeys.Contains(k)).ToList();
            if (remaining.Count != currentKeys.Count)
                await SaveIndexKeysAsync(remaining, cancellationToken);
        }
        finally
        {
            _indexLock.Release();
        }
    }

    private static string BuildCacheKey(string repositoryName, string developerEmail)
        => $"msm:active_work:{StoredDeveloperState.BuildKey(repositoryName, developerEmail)}";

    private async Task<StoredDeveloperState?> GetStateAsync(string key, CancellationToken cancellationToken)
    {
        var raw = await cache.GetStringAsync(key, cancellationToken);
        return string.IsNullOrWhiteSpace(raw)
            ? null
            : JsonSerializer.Deserialize<StoredDeveloperState>(raw, JsonOptions);
    }

    private async Task SaveStateAsync(string key, StoredDeveloperState state, CancellationToken cancellationToken)
    {
        var payload = JsonSerializer.Serialize(state, JsonOptions);
        await cache.SetStringAsync(
            key,
            payload,
            new DistributedCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = TimeSpan.FromHours(_options.StaleExpirationHours)
            },
            cancellationToken);

        await _indexLock.WaitAsync(cancellationToken);
        try
        {
            var keys = await GetIndexKeysAsync(cancellationToken);
            if (!keys.Contains(key, StringComparer.OrdinalIgnoreCase))
            {
                keys.Add(key);
                await SaveIndexKeysAsync(keys, cancellationToken);
            }
        }
        finally
        {
            _indexLock.Release();
        }
    }

    private async Task<List<string>> GetIndexKeysAsync(CancellationToken cancellationToken)
    {
        var raw = await cache.GetStringAsync(IndexKey, cancellationToken);
        return string.IsNullOrWhiteSpace(raw)
            ? []
            : JsonSerializer.Deserialize<List<string>>(raw, JsonOptions) ?? [];
    }

    private Task SaveIndexKeysAsync(List<string> keys, CancellationToken cancellationToken)
    {
        var raw = JsonSerializer.Serialize(keys, JsonOptions);
        return cache.SetStringAsync(IndexKey, raw, cancellationToken);
    }
}
