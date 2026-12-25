using MSM.CLI.Watcher;
using MSM.COMMON.Dtos;
using MSM.COMMON.Enums;
using Xunit;

namespace MSM.Tests;

public class TeamDigestTests
{
    private const string Me = "me@company.com";

    private static readonly Dictionary<string, string> Shop = new() { ["shop"] = "Online Shop" };
    private static readonly Dictionary<string, string> ShopAndBlog = new() { ["shop"] = "Online Shop", ["blog"] = "Team Blog" };

    private static DeveloperActivitySummaryDto Dev(string name, ActivityStatus status = ActivityStatus.Active)
        => new($"{name}@company.com", name, "shop", "main", status, [], null, [], DateTime.UnixEpoch);

    private static PlanItemDto Item(Guid id, PlanItemStatus status, string? changedBy = "ann@company.com", string repository = "shop", string title = "Task")
        => new(id, Guid.Empty, repository, title, null, null, status, "Medium", null, null, null, null, [],
            DateTime.UnixEpoch, DateTime.UnixEpoch, UpdatedByEmail: changedBy);

    [Fact]
    public void TakeNews_NamesTheProjectAndWhoDidWhat_Once()
    {
        var digest = new TeamDigest(Me);
        var (finished, moved, mine) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        digest.ObserveActivity([Dev("Old")]);
        digest.ObservePlan(Shop, [Item(finished, PlanItemStatus.Todo), Item(moved, PlanItemStatus.Todo), Item(mine, PlanItemStatus.Todo)]);
        Assert.Null(digest.TakeNews());

        digest.ObserveActivity([Dev("Old"), Dev("Ann"), Dev("me")]);
        digest.ObservePlan(new Dictionary<string, string> { ["Shop"] = "Online Shop" },
        [
            Item(finished, PlanItemStatus.Done, title: "Cart page"), Item(moved, PlanItemStatus.InReview, title: "Login"), Item(mine, PlanItemStatus.Done, Me),
            Item(Guid.NewGuid(), PlanItemStatus.Todo, title: "Refunds"), Item(Guid.NewGuid(), PlanItemStatus.Todo, title: "Receipts"), Item(Guid.NewGuid(), PlanItemStatus.Todo, Me)
        ]);

        Assert.Equal(
            new TeamNews("News from Online Shop", "Ann started working\nAnn finished: Cart page\nAnn moved to In Review: Login\nAnn added: Refunds, Receipts"),
            digest.TakeNews());
        Assert.Null(digest.TakeNews());
    }

    [Fact]
    public void WorkOf_PrefersAgentTasks_ThenTheAnnouncedTask_ThenFiles()
    {
        var file = new ActiveFileDto("src/Cart.cs", DateTime.UnixEpoch, false);
        var idle = Dev("Ann");
        var editing = idle with { ModifiedFiles = [file] };
        var announced = editing with { ClaimedTaskSummary = "Cart page", Agents = [new AgentWorkDto("1", "Cursor", [], [])] };

        Assert.Equal("On branch main", TeamDigest.WorkOf(idle));
        Assert.Equal("Editing Cart.cs", TeamDigest.WorkOf(editing));
        Assert.Equal("Editing 2 files on main", TeamDigest.WorkOf(idle with { ModifiedFiles = [file, file] }));
        Assert.Equal("Cart page", TeamDigest.WorkOf(announced));
        Assert.Equal("Claude: Login", TeamDigest.WorkOf(announced with { Agents = [new AgentWorkDto("2", "Claude", ["Login"], [])] }));
    }

    [Fact]
    public void TakeNews_IgnoresShortBreaks_AndTasksOfAProjectJustJoined()
    {
        var digest = new TeamDigest(Me);
        digest.ObserveActivity([Dev("Ann")]);
        digest.ObservePlan(Shop, []);

        digest.ObserveActivity([Dev("Ann", ActivityStatus.Idle)]);
        digest.ObserveActivity([Dev("Ann")]);
        digest.ObservePlan(ShopAndBlog, [Item(Guid.NewGuid(), PlanItemStatus.Todo, repository: "blog")]);
        Assert.Null(digest.TakeNews());

        digest.ObservePlan(ShopAndBlog, [Item(Guid.NewGuid(), PlanItemStatus.Todo, repository: "blog")]);
        Assert.Equal(new TeamNews("News from Team Blog", "Ann added: Task"), digest.TakeNews());

        digest.ObserveActivity([Dev("Ann"), Dev("Bob")]);
        digest.ObservePlan(ShopAndBlog, [Item(Guid.NewGuid(), PlanItemStatus.Todo, repository: "blog", title: "Comments")]);
        Assert.Equal(new TeamNews("News from 2 projects", "Online Shop: Bob started working\nTeam Blog: Ann added: Comments"), digest.TakeNews());
    }
}
