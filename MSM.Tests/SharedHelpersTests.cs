using System.Net;
using Microsoft.Extensions.Options;
using MSM.BL.Concrete;
using MSM.BL.Helpers;
using MSM.BL.Options;
using MSM.COMMON.Dtos;
using MSM.COMMON.Enums;
using MSM.DAL.Concrete.InMemory;
using MSM.DAL.Entities;
using Xunit;

namespace MSM.Tests;

public class SharedHelpersTests
{
    private static readonly FakeTimeProvider Time = new(new DateTimeOffset(2026, 12, 23, 12, 0, 0, TimeSpan.Zero));

    [Fact]
    public void FindActiveMember_MatchesIdOrEmail_AndIgnoresPendingInvites()
    {
        var id = Guid.NewGuid();
        ProjectMemberEntity[] members =
        [
            new() { DeveloperId = id, Email = "a@example.test", Status = "Active" },
            new() { DeveloperId = null, Email = "b@example.test", Status = "Invited" }
        ];

        Assert.NotNull(members.FindActiveMember(id, "other@example.test"));
        Assert.NotNull(members.FindActiveMember(Guid.NewGuid(), " A@Example.test "));
        Assert.Null(members.FindActiveMember(Guid.NewGuid(), "b@example.test"));
        Assert.Null(members.FindActiveMember(Guid.NewGuid(), string.Empty));
    }

    [Fact]
    public async Task ClaimAsync_NormalizesFiles_AndShowsTheClaimInActiveWork()
    {
        var options = Options.Create(new MsmOptions());
        var store = new InMemoryActiveWorkStore(options, Time);
        var service = new TaskClaimService(
            new InMemoryTaskClaimRepository(), new InMemoryDeveloperRepository(), store, new NullTeamNotificationPublisher(), options, Time);

        var claim = await service.ClaimAsync(new TaskClaimRequestDto(
            "Dev@Example.test", "Dev", "shop-app", "", " Login ", ["src\\Login.cs", "src/Login.cs"]));

        Assert.Equal("dev@example.test", claim.DeveloperEmail);
        Assert.Equal("HEAD", claim.ActiveBranch);
        Assert.Single(claim.PlannedFiles);
        Assert.Equal("Login", Assert.Single(await store.GetActiveWorkAsync("shop-app")).ClaimedTaskSummary);
        Assert.Empty(await store.GetActiveWorkAsync("other-app"));
    }

    [Fact]
    public async Task AzureDevOpsSync_ImportsCommitsAndPullRequestsOnce()
    {
        var projects = new InMemoryProjectRepository();
        var events = new InMemoryRepositoryEventRepository();
        var owner = Guid.NewGuid();
        var project = new ProjectEntity
        {
            Id = Guid.NewGuid(),
            Name = "Shop",
            RepositoryName = "shop-app",
            AzureDevOpsOrgUrl = "https://8.8.8.8/org",
            AzureDevOpsProject = "shop",
            AzureDevOpsRepository = "shop-app",
            AzureDevOpsPat = "test-value"
        };
        await projects.CreateProjectAsync(project, new ProjectMemberEntity
        {
            Id = Guid.NewGuid(),
            ProjectId = project.Id,
            DeveloperId = owner,
            Email = "o@example.test",
            Role = "Owner",
            Status = "Active"
        });
        var service = new AzureDevOpsSyncService(
            new HttpClient(new FakeDevOps()), projects, events, new InMemoryDeveloperRepository(),
            new NullTeamNotificationPublisher(), Options.Create(new MsmOptions()), Time);

        var denied = await service.SyncProjectAsync(project.Id, Guid.NewGuid(), "x@example.test", false);
        var first = await service.SyncProjectAsync(project.Id, owner, "o@example.test", false);
        var second = await service.SyncProjectAsync(project.Id, owner, "o@example.test", false);

        Assert.Equal(403, denied.Error!.StatusCode);
        Assert.Equal((1, 1), (first.Value!.CommitsImported, first.Value.PullRequestsImported));
        Assert.Equal((0, 0), (second.Value!.CommitsImported, second.Value.PullRequestsImported));
        var saved = await events.GetRecentByRepositoryAsync("shop-app", 10);
        Assert.Equal(new DateTime(2026, 12, 20, 8, 0, 0), saved.Single(e => e.EventType == DevOpsEventType.GitPush).OccurredAtUtc);
        Assert.Equal("feature/pay", saved.Single(e => e.EventType == DevOpsEventType.PullRequestCompleted).SourceBranch);
    }

    private sealed class FakeDevOps : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var json = request.RequestUri!.AbsolutePath.EndsWith("/commits", StringComparison.Ordinal)
                ? """{"value":[{"commitId":"abcdef123456","comment":"Add login","author":{"email":"d@example.test","name":"D","date":"2026-12-20T10:00:00+02:00"}}]}"""
                : """{"value":[{"pullRequestId":7,"status":"completed","title":"Pay","sourceRefName":"refs/heads/feature/pay","targetRefName":"refs/heads/main","creationDate":"2026-12-21T08:00:00Z"}]}""";
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json) });
        }
    }
}
