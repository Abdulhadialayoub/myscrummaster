using Microsoft.Extensions.Options;
using MSM.BL.Options;
using MSM.BL.Concrete;
using MSM.COMMON.Dtos;
using MSM.COMMON.Enums;
using Xunit;

namespace MSM.Tests;

public class OverlapEngineTests
{
    private static (InMemoryActiveWorkStore Store, OverlapEngine Engine, FakeTimeProvider Time) CreateSut()
    {
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 12, 8, 12, 0, 0, TimeSpan.Zero));
        var options = Options.Create(new MsmOptions());
        var store = new InMemoryActiveWorkStore(options, time);
        var engine = new OverlapEngine(store);
        return (store, engine, time);
    }

    [Fact]
    public async Task DirectFileConflict_ReturnsDirectConflict()
    {
        var (store, engine, time) = CreateSut();
        await store.RecordHeartbeatAsync(new DeveloperHeartbeatDto(
            "abdulhadi@company.com",
            "Abdulhadi",
            "MyScrumMasterApi",
            "feature/auth",
            [new ActiveFileDto("Services/AuthService.cs", time.GetUtcNow().UtcDateTime, false)],
            time.GetUtcNow().UtcDateTime));

        var result = await engine.CheckOverlapAsync(new OverlapCheckRequestDto(
            "mehmet@company.com",
            "MyScrumMasterApi",
            "feature/login",
            "Implement JWT token validation",
            ["./Services/AuthService.cs"]));

        Assert.True(result.HasOverlap);
        Assert.Equal(OverlapStatus.DirectConflict, result.Status);
        Assert.Single(result.Matches);
        Assert.Equal("abdulhadi@company.com", result.Matches[0].DeveloperEmail);
        Assert.Contains("Services/AuthService.cs", result.Matches[0].MatchedFiles);
    }

    [Fact]
    public async Task SameDeveloper_IsExcludedFromOverlap()
    {
        var (store, engine, time) = CreateSut();
        await store.RecordHeartbeatAsync(new DeveloperHeartbeatDto(
            "abdulhadi@company.com",
            "Abdulhadi",
            "MyScrumMasterApi",
            "feature/auth",
            [new ActiveFileDto("Services/AuthService.cs", time.GetUtcNow().UtcDateTime, false)],
            time.GetUtcNow().UtcDateTime));

        var result = await engine.CheckOverlapAsync(new OverlapCheckRequestDto(
            "ABDULHADI@company.com",
            "MyScrumMasterApi",
            "feature/auth",
            "AuthService update",
            ["Services/AuthService.cs"]));

        Assert.False(result.HasOverlap);
        Assert.Equal(OverlapStatus.Clear, result.Status);
        Assert.Empty(result.Matches);
    }

    [Fact]
    public async Task OwnAgents_WarnEachOther_UntilTheTaskEnds()
    {
        var (store, engine, time) = CreateSut();

        Task ReportAsync(string agentId, string? task, params string[] files) => store.RecordHeartbeatAsync(new DeveloperHeartbeatDto(
            "me@company.com", "Me", "shop", "main",
            [new ActiveFileDto("src/both-see-this.js", time.GetUtcNow().UtcDateTime, false)],
            time.GetUtcNow().UtcDateTime, new AgentWorkDto(agentId, "Kiro", task is null ? [] : [task], [.. files])));
        Task<OverlapCheckResponseDto> CheckAsync(string email, string? agentId, string task, params string[] files) => engine.CheckOverlapAsync(
            new OverlapCheckRequestDto(email, "shop", "main", task, [.. files], agentId));

        await ReportAsync("a", "Add tax", "./src/cart.js");
        await ReportAsync("b", "Write docs", "README.md");

        var sameFile = await CheckAsync("me@company.com", "b", "Add discount", "src/cart.js");
        Assert.Equal(OverlapStatus.DirectConflict, sameFile.Status);
        Assert.Equal("Kiro", Assert.Single(sameFile.Matches).OwnAgentName);
        Assert.Equal(OverlapStatus.DirectConflict, (await CheckAsync("me@company.com", "b", "add tax")).Status);

        // Its own task, a file that both only see as modified, and callers without an agent do not warn.
        Assert.False((await CheckAsync("me@company.com", "a", "Add tax", "src/cart.js")).HasOverlap);
        Assert.False((await CheckAsync("me@company.com", "b", "Other", "src/both-see-this.js")).HasOverlap);
        Assert.False((await CheckAsync("me@company.com", null, "Add tax", "src/cart.js")).HasOverlap);
        // Teammates see the files of every agent, not only of the last one.
        Assert.Equal(OverlapStatus.DirectConflict, (await CheckAsync("ali@company.com", "c", "Add discount", "src/cart.js")).Status);

        await ReportAsync("a", null);
        Assert.False((await CheckAsync("me@company.com", "b", "Add discount", "src/cart.js")).HasOverlap);

        time.Advance(TimeSpan.FromMinutes(3));
        Assert.False((await CheckAsync("me@company.com", "a", "Write docs", "README.md")).HasOverlap);
    }

    [Fact]
    public async Task SynonymPrompt_MatchesAuthBranchAndFile_AsInProgress()
    {
        var (store, engine, time) = CreateSut();
        await store.RecordHeartbeatAsync(new DeveloperHeartbeatDto(
            "abdulhadi@company.com",
            "Abdulhadi",
            "MyScrumMasterApi",
            "feature/auth",
            [new ActiveFileDto("Services/AuthService.cs", time.GetUtcNow().UtcDateTime, true)],
            time.GetUtcNow().UtcDateTime));

        var result = await engine.CheckOverlapAsync(new OverlapCheckRequestDto(
            "mehmet@company.com",
            "MyScrumMasterApi",
            "main",
            "Implement user sign-in and authentication service",
            null));

        Assert.True(result.HasOverlap);
        Assert.Equal(OverlapStatus.InProgress, result.Status);
        Assert.Single(result.Matches);
        Assert.Equal("feature/auth", result.Matches[0].Branch);
    }

    [Fact]
    public async Task ClaimedTask_DetectedBeforeAnyFileModified()
    {
        var (store, engine, time) = CreateSut();
        var now = time.GetUtcNow().UtcDateTime;
        await store.RecordTaskClaimAsync(new TaskClaimResponseDto(
            Guid.NewGuid(),
            "abdulhadi@company.com",
            "Abdulhadi",
            "MyScrumMasterApi",
            "feature/payments",
            "Adding Stripe billing and checkout flow",
            ["Services/PaymentService.cs"],
            now,
            now.AddHours(8)));

        var result = await engine.CheckOverlapAsync(new OverlapCheckRequestDto(
            "mehmet@company.com",
            "MyScrumMasterApi",
            "main",
            "Implement payment checkout service",
            []));

        Assert.True(result.HasOverlap);
        Assert.Equal(OverlapStatus.InProgress, result.Status);
        Assert.Equal("abdulhadi@company.com", result.Matches[0].DeveloperEmail);
    }

    [Fact]
    public async Task StaleDeveloperActivity_DowngradesSeverityToRelated()
    {
        var (store, engine, time) = CreateSut();
        await store.RecordHeartbeatAsync(new DeveloperHeartbeatDto(
            "abdulhadi@company.com",
            "Abdulhadi",
            "MyScrumMasterApi",
            "feature/auth",
            [new ActiveFileDto("Services/AuthService.cs", time.GetUtcNow().UtcDateTime, false)],
            time.GetUtcNow().UtcDateTime));

        time.Advance(TimeSpan.FromHours(6)); // > IdleWindowMinutes (240m) -> Stale

        var result = await engine.CheckOverlapAsync(new OverlapCheckRequestDto(
            "mehmet@company.com",
            "MyScrumMasterApi",
            "main",
            "Update AuthService",
            ["Services/AuthService.cs"]));

        Assert.True(result.HasOverlap);
        Assert.Equal(OverlapStatus.Related, result.Status);
        Assert.Equal(ActivityStatus.Stale, result.Matches[0].ActivityStatus);
    }
}
