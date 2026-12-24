using Microsoft.Extensions.Options;
using MSM.BL.Concrete;
using MSM.BL.Options;
using MSM.DAL.Concrete.InMemory;
using MSM.DAL.Entities;
using Xunit;

namespace MSM.Tests;

public class ActivityRetentionServiceTests
{
    [Fact]
    public async Task DeleteOldActivity_UsesTheServerDefault_ThenTheDashboardValue()
    {
        var now = new DateTimeOffset(2026, 12, 24, 10, 0, 0, TimeSpan.Zero);
        var events = new InMemoryRepositoryEventRepository();
        var claims = new InMemoryTaskClaimRepository();
        var service = new ActivityRetentionService(
            new InMemorySystemSettingsRepository(), events, claims, Options.Create(new MsmOptions()), new FakeTimeProvider(now));

        foreach (var hoursAgo in new[] { 1, 30, 100 })
        {
            var time = now.UtcDateTime.AddHours(-hoursAgo);
            await events.AddAsync(new RepositoryActivityEventEntity { RepositoryName = "shop", Title = $"{hoursAgo}", CreatedAtUtc = time });
        }
        await claims.AddAsync(new TaskClaimEntity { RepositoryName = "shop", ExpiresAtUtc = now.UtcDateTime.AddHours(-100) });
        await claims.AddAsync(new TaskClaimEntity { RepositoryName = "shop", ExpiresAtUtc = now.UtcDateTime.AddHours(2) });

        await service.UpdateAsync(0);
        Assert.Equal(0, await service.DeleteOldActivityAsync());

        await service.UpdateAsync(72);
        Assert.Equal(2, await service.DeleteOldActivityAsync());
        Assert.Equal(["1", "30"], (await events.GetRecentByRepositoryAsync("shop")).Select(e => e.Title).Order());
        Assert.Single(await claims.GetActiveByRepositoryAsync("shop", now.UtcDateTime));

        var untouched = new ActivityRetentionService(
            new InMemorySystemSettingsRepository(), events, claims, Options.Create(new MsmOptions()), new FakeTimeProvider(now));
        Assert.Equal(24, (await untouched.GetAsync()).Hours);
        Assert.Equal(1, await untouched.DeleteOldActivityAsync());
    }
}
