using System.Collections.Concurrent;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Options;
using MSM.BL.Concrete;
using MSM.BL.Options;
using MSM.COMMON.Dtos;
using MSM.COMMON.Enums;
using Xunit;

namespace MSM.Tests;

public class ActiveWorkStoreTests
{
    [Fact]
    public async Task ActivityStatus_TransitionsFromActiveToIdleToStale_AndExpires()
    {
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 12, 8, 10, 0, 0, TimeSpan.Zero));
        var store = new InMemoryActiveWorkStore(Options.Create(new BrainOptions()), time);

        await store.RecordHeartbeatAsync(new DeveloperHeartbeatDto(
            "dev@company.com",
            "Dev",
            "RepoA",
            "feature/test",
            [new ActiveFileDto("Program.cs", time.GetUtcNow().UtcDateTime, false)],
            time.GetUtcNow().UtcDateTime));

        var activeList = await store.GetActiveWorkAsync("RepoA");
        Assert.Single(activeList);
        Assert.Equal(ActivityStatus.Active, activeList[0].Status);

        time.Advance(TimeSpan.FromMinutes(30));
        var idleList = await store.GetActiveWorkAsync("RepoA");
        Assert.Equal(ActivityStatus.Idle, idleList[0].Status);

        time.Advance(TimeSpan.FromHours(5));
        var staleList = await store.GetActiveWorkAsync("RepoA");
        Assert.Equal(ActivityStatus.Stale, staleList[0].Status);

        time.Advance(TimeSpan.FromHours(24));
        var expiredList = await store.GetActiveWorkAsync("RepoA");
        Assert.Empty(expiredList);
    }

    [Fact]
    public async Task FiltersByRepositoryAndBranch_AndMergesTaskClaim()
    {
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 12, 8, 10, 0, 0, TimeSpan.Zero));
        var store = new InMemoryActiveWorkStore(Options.Create(new BrainOptions()), time);
        var now = time.GetUtcNow().UtcDateTime;

        await store.RecordHeartbeatAsync(new DeveloperHeartbeatDto(
            "dev1@company.com",
            "Dev 1",
            "RepoA",
            "feature/auth",
            [new ActiveFileDto("Auth.cs", now, true)],
            now));

        await store.RecordTaskClaimAsync(new TaskClaimResponseDto(
            Guid.NewGuid(),
            "dev1@company.com",
            "Dev 1",
            "RepoA",
            "feature/auth",
            "JWT login",
            ["AuthController.cs"],
            now,
            now.AddHours(8)));

        await store.RecordHeartbeatAsync(new DeveloperHeartbeatDto(
            "dev2@company.com",
            "Dev 2",
            "RepoB",
            "main",
            [],
            now));

        var repoA = await store.GetActiveWorkAsync("RepoA", "feature/auth");
        Assert.Single(repoA);
        Assert.Equal("JWT login", repoA[0].ClaimedTaskSummary);
        Assert.Contains("AuthController.cs", repoA[0].PlannedFiles);
        Assert.Single(repoA[0].ModifiedFiles);
    }

    [Fact]
    public async Task InMemoryStore_ClampsFutureHeartbeatTimestamp_SoEntryExpiresNormally()
    {
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 12, 8, 10, 0, 0, TimeSpan.Zero));
        var store = new InMemoryActiveWorkStore(Options.Create(new BrainOptions()), time);

        var summary = await store.RecordHeartbeatAsync(new DeveloperHeartbeatDto(
            "future@company.com",
            "Future",
            "RepoA",
            "main",
            [],
            new DateTime(2099, 1, 1, 0, 0, 0, DateTimeKind.Utc)));

        Assert.Equal(time.GetUtcNow().UtcDateTime, summary.LastHeartbeatUtc);

        time.Advance(TimeSpan.FromHours(25));
        var remaining = await store.GetActiveWorkAsync("RepoA");
        Assert.Empty(remaining);
    }

    [Fact]
    public async Task DistributedStore_HandlesConcurrentHeartbeatAndClaim_AndPrunesExpiredKeysSafely()
    {
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 12, 8, 10, 0, 0, TimeSpan.Zero));
        var cache = new FakeDistributedCache();
        var store = new DistributedActiveWorkStore(cache, Options.Create(new BrainOptions()), time);
        var now = time.GetUtcNow().UtcDateTime;

        await store.RecordHeartbeatAsync(new DeveloperHeartbeatDto(
            "old@company.com", "Old Dev", "RepoA", "main", [], now));

        time.Advance(TimeSpan.FromHours(25));
        now = time.GetUtcNow().UtcDateTime;

        var hbTask = store.RecordHeartbeatAsync(new DeveloperHeartbeatDto(
            "dev@company.com", "Dev", "RepoA", "feature/x", [new ActiveFileDto("A.cs", now, false)], now));
        var claimTask = store.RecordTaskClaimAsync(new TaskClaimResponseDto(
            Guid.NewGuid(), "dev@company.com", "Dev", "RepoA", "feature/x", "Build X", ["B.cs"], now, now.AddHours(4)));

        await Task.WhenAll(hbTask, claimTask);

        var active = await store.GetActiveWorkAsync("RepoA");
        Assert.Single(active);
        Assert.Equal("dev@company.com", active[0].DeveloperEmail);
        Assert.Equal("Build X", active[0].ClaimedTaskSummary);
        Assert.Single(active[0].ModifiedFiles);
        Assert.Single(active[0].PlannedFiles);
    }

    private sealed class FakeDistributedCache : IDistributedCache
    {
        private readonly ConcurrentDictionary<string, byte[]> _entries = new(StringComparer.Ordinal);

        public byte[]? Get(string key) => _entries.TryGetValue(key, out var v) ? v : null;
        public Task<byte[]?> GetAsync(string key, CancellationToken token = default) => Task.FromResult(Get(key));
        public void Refresh(string key) { }
        public Task RefreshAsync(string key, CancellationToken token = default) => Task.CompletedTask;
        public void Remove(string key) => _entries.TryRemove(key, out _);
        public Task RemoveAsync(string key, CancellationToken token = default) { Remove(key); return Task.CompletedTask; }
        public void Set(string key, byte[] value, DistributedCacheEntryOptions options) => _entries[key] = value;
        public Task SetAsync(string key, byte[] value, DistributedCacheEntryOptions options, CancellationToken token = default)
        {
            Set(key, value, options);
            return Task.CompletedTask;
        }
    }
}
