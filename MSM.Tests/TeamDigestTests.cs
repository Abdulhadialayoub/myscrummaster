using MSM.CLI.Watcher;
using MSM.COMMON.Dtos;
using MSM.COMMON.Enums;
using Xunit;

namespace MSM.Tests;

public class TeamDigestTests
{
    private const string Me = "me@company.com";

    private static DeveloperActivitySummaryDto Dev(string name, ActivityStatus status = ActivityStatus.Active)
        => new($"{name}@company.com", name, "shop", "main", status, [], null, [], DateTime.UnixEpoch);

    private static PlanItemDto Item(Guid id, PlanItemStatus status, string? changedBy = "ann@company.com", string repository = "shop")
        => new(id, Guid.Empty, repository, "Task", null, null, status, "Medium", null, null, null, null, [],
            DateTime.UnixEpoch, DateTime.UnixEpoch, UpdatedByEmail: changedBy);

    [Fact]
    public void TakeSummary_CombinesTeamChanges_AndReportsThemOnce()
    {
        var digest = new TeamDigest(Me);
        var (finished, moved, mine) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        digest.ObserveActivity([Dev("Old")]);
        digest.ObservePlan(["shop"], [Item(finished, PlanItemStatus.Todo), Item(moved, PlanItemStatus.Todo), Item(mine, PlanItemStatus.Todo)]);
        Assert.Null(digest.TakeSummary());

        digest.ObserveActivity([Dev("Old"), Dev("Ann"), Dev("me")]);
        digest.ObservePlan(["Shop"],
        [
            Item(finished, PlanItemStatus.Done), Item(moved, PlanItemStatus.InProgress), Item(mine, PlanItemStatus.Done, Me),
            Item(Guid.NewGuid(), PlanItemStatus.Todo), Item(Guid.NewGuid(), PlanItemStatus.Todo), Item(Guid.NewGuid(), PlanItemStatus.Todo, Me)
        ]);

        Assert.Equal("Ann started working · 2 new tasks · 1 task done · 1 task moved", digest.TakeSummary());
        Assert.Null(digest.TakeSummary());
    }

    [Fact]
    public void TakeSummary_IgnoresShortBreaks_AndTasksOfAProjectJustJoined()
    {
        var digest = new TeamDigest(Me);
        digest.ObserveActivity([Dev("Ann")]);
        digest.ObservePlan(["shop"], []);

        digest.ObserveActivity([Dev("Ann", ActivityStatus.Idle)]);
        digest.ObserveActivity([Dev("Ann")]);
        digest.ObservePlan(["shop", "blog"], [Item(Guid.NewGuid(), PlanItemStatus.Todo, repository: "blog")]);
        Assert.Null(digest.TakeSummary());

        digest.ObservePlan(["shop", "blog"], [Item(Guid.NewGuid(), PlanItemStatus.Todo, repository: "blog")]);
        Assert.Equal("1 new task", digest.TakeSummary());
    }
}
