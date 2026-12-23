using System.Text.Json;
using MSM.BL.Concrete;
using MSM.COMMON.Enums;
using MSM.DAL.Concrete.InMemory;
using Xunit;

namespace MSM.Tests;

public class AzureDevOpsWebhookServiceTests
{
    private static (AzureDevOpsWebhookService Service, InMemoryDeveloperRepository Devs, InMemoryRepositoryEventRepository Events) CreateSut()
    {
        var devs = new InMemoryDeveloperRepository();
        var events = new InMemoryRepositoryEventRepository();
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 12, 8, 14, 0, 0, TimeSpan.Zero));
        var service = new AzureDevOpsWebhookService(devs, events, new NullBrainNotificationPublisher(), time);
        return (service, devs, events);
    }

    [Fact]
    public async Task GitPush_ParsesBranchDeveloperAndPersistsEvent()
    {
        var (service, devs, events) = CreateSut();
        const string json = """
        {
          "eventType": "git.push",
          "resource": {
            "pushId": 42,
            "date": "2026-12-08T13:55:00Z",
            "pushedBy": {
              "displayName": "Abdulhadi",
              "uniqueName": "abdulhadi@company.com"
            },
            "repository": {
              "name": "MyScrumMasterApi"
            },
            "refUpdates": [
              { "name": "refs/heads/feature/auth" }
            ],
            "commits": [
              { "comment": "Add JWT middleware" }
            ]
          }
        }
        """;

        using var doc = JsonDocument.Parse(json);
        var ack = await service.ProcessAsync(doc.RootElement);

        Assert.True(ack.Accepted);
        Assert.Equal("git.push", ack.EventType);

        var dev = await devs.GetByEmailAsync("abdulhadi@company.com");
        Assert.NotNull(dev);
        Assert.Equal("Abdulhadi", dev.DisplayName);

        var recent = await events.GetRecentByRepositoryAsync("MyScrumMasterApi");
        Assert.Single(recent);
        Assert.Equal(DevOpsEventType.GitPush, recent[0].EventType);
        Assert.Equal("feature/auth", recent[0].SourceBranch);
        Assert.Contains("Add JWT middleware", recent[0].Title);
    }

    [Fact]
    public async Task PullRequestCreated_ParsesBranchesAndTitle()
    {
        var (service, _, events) = CreateSut();
        const string json = """
        {
          "eventType": "git.pullrequest.created",
          "resource": {
            "pullRequestId": 107,
            "status": "active",
            "title": "Implement Order Cancellation",
            "description": "Adds idempotent order cancellation handler",
            "sourceRefName": "refs/heads/feature/order-cancel",
            "targetRefName": "refs/heads/main",
            "createdBy": {
              "displayName": "Mehmet",
              "uniqueName": "mehmet@company.com"
            },
            "repository": {
              "name": "MyScrumMasterApi"
            }
          }
        }
        """;

        using var doc = JsonDocument.Parse(json);
        var ack = await service.ProcessAsync(doc.RootElement);

        Assert.True(ack.Accepted);
        var recent = await events.GetRecentByRepositoryAsync("MyScrumMasterApi");
        Assert.Single(recent);
        Assert.Equal(DevOpsEventType.PullRequestCreated, recent[0].EventType);
        Assert.Equal("feature/order-cancel", recent[0].SourceBranch);
        Assert.Equal("main", recent[0].TargetBranch);
        Assert.Contains("Implement Order Cancellation", recent[0].Title);
    }

    [Fact]
    public async Task UnsupportedEventType_ReturnsAcceptedFalse()
    {
        var (service, _, _) = CreateSut();
        using var doc = JsonDocument.Parse("""{ "eventType": "build.complete", "resource": { "repository": { "name": "Repo" } } }""");

        var ack = await service.ProcessAsync(doc.RootElement);

        Assert.False(ack.Accepted);
    }

    [Fact]
    public async Task GitPush_DuplicateRetry_IsIgnoredAndUnsafeUrlIsStripped()
    {
        var (service, _, events) = CreateSut();
        const string json = """
        {
          "eventType": "git.push",
          "resource": {
            "pushId": 99,
            "remoteUrl": "javascript:alert(1)",
            "repository": { "name": "MyScrumMasterApi" },
            "refUpdates": [{ "name": "refs/heads/main" }],
            "commits": [{ "comment": "Initial commit" }]
          }
        }
        """;

        using var doc = JsonDocument.Parse(json);
        var first = await service.ProcessAsync(doc.RootElement);
        var retry = await service.ProcessAsync(doc.RootElement);

        Assert.True(first.Accepted);
        Assert.True(retry.Accepted);
        var recent = await events.GetRecentByRepositoryAsync("MyScrumMasterApi");
        Assert.Single(recent);
        Assert.Null(recent[0].ExternalUrl);
    }
}
