using Microsoft.Extensions.Options;
using MSM.BL.Abstract;
using MSM.BL.Concrete;
using MSM.BL.Helpers;
using MSM.BL.Options;
using MSM.COMMON.Dtos;
using MSM.DAL.Concrete.InMemory;
using MSM.DAL.Entities;
using Xunit;

namespace MSM.Tests;

public class ProjectMessageServiceTests
{
    private const string Owner = "owner@company.com";
    private const string Ann = "ann@company.com";
    private const string Invited = "invited@company.com";
    private const string Outsider = "outsider@company.com";

    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 24, 10, 0, 0, TimeSpan.Zero));
    private readonly InMemoryDeveloperRepository _developers = new();
    private readonly InMemoryProjectRepository _projects = new();
    private readonly InMemoryProjectPlanRepository _plan = new();
    private readonly RecordingPublisher _published = new();
    private readonly Dictionary<string, Guid> _ids = [];

    private async Task<Guid> CreateProjectAsync()
    {
        foreach (var email in new[] { Owner, Ann, Invited, Outsider })
            _ids[email] = (await _developers.UpsertAsync(email, email.Split('@')[0], null, _time.GetUtcNow().UtcDateTime)).Id;

        var options = Options.Create(new MsmOptions());
        var service = new ProjectService(_projects, _developers, _published, new InMemoryActiveWorkStore(options, _time), options, _time);
        var project = (await service.CreateProjectAsync(_ids[Owner], Owner, "owner", new CreateProjectRequestDto("Shop", "shop", null))).Value!;
        await service.JoinByInviteCodeAsync(_ids[Ann], Ann, "ann", project.InviteCode);
        await service.AddMemberAsync(project.Id, _ids[Owner], Owner, false, new AddProjectMemberRequestDto(Invited, null));
        return project.Id;
    }

    [Fact]
    public async Task Messages_AreForActiveMembersOnly_AndTaskNotesStaySeparateFromTheChat()
    {
        var projectId = await CreateProjectAsync();
        var service = new ProjectMessageService(new InMemoryProjectMessageRepository(), _projects, _plan, _published, Options.Create(new MsmOptions()), _time);
        var task = await _plan.AddAsync(new ProjectPlanItemEntity { ProjectId = projectId, Title = "Login" });
        var foreignTask = await _plan.AddAsync(new ProjectPlanItemEntity { ProjectId = Guid.NewGuid(), Title = "Other" });

        Assert.True((await service.PostAsync(projectId, _ids[Owner], Owner, "owner", new PostMessageRequestDto(" Hello "))).IsSuccess);
        Assert.True((await service.PostAsync(projectId, _ids[Ann], Ann, "ann", new PostMessageRequestDto("Use OAuth", task.Id))).IsSuccess);

        Assert.Equal(["Hello"], (await service.GetAsync(projectId, null, _ids[Ann], Ann)).Value!.Select(m => m.Text));
        var note = Assert.Single((await service.GetAsync(projectId, task.Id, _ids[Owner], Owner)).Value!);
        Assert.Equal(("Use OAuth", "Login", "Shop"), (note.Text, note.PlanItemTitle, note.ProjectName));
        Assert.All(_published.Messages, m => Assert.Equal(new[] { _ids[Owner], _ids[Ann] }.Order(), m.Readers.Order()));

        foreach (var email in new[] { Outsider, Invited })
        {
            Assert.Equal(403, (await service.GetAsync(projectId, null, _ids[email], email)).Error!.StatusCode);
            Assert.Equal(403, (await service.PostAsync(projectId, _ids[email], email, null, new PostMessageRequestDto("Hi"))).Error!.StatusCode);
        }
        Assert.Equal(404, (await service.GetAsync(projectId, foreignTask.Id, _ids[Owner], Owner)).Error!.StatusCode);
        Assert.Equal(2, _published.Messages.Count);
    }

    [Fact]
    public async Task Messages_AreStoredEncrypted_AndStayReadableWhenASeparateKeyIsAdded()
    {
        var projectId = await CreateProjectAsync();
        var stored = new InMemoryProjectMessageRepository();
        ProjectMessageService Service(MsmOptions options) => new(stored, _projects, _plan, _published, Options.Create(options), _time);
        var signingKey = TestSecrets.Get("signing");
        var longest = new string('\u20ac', 2000);
        async Task<List<string>> ReadAsync(MsmOptions options)
            => [.. (await Service(options).GetAsync(projectId, null, _ids[Ann], Ann)).Value!.Select(m => m.Text)];

        await Service(new MsmOptions { JwtSigningKey = signingKey }).PostAsync(projectId, _ids[Owner], Owner, "owner", new PostMessageRequestDto(longest));
        var row = Assert.Single(await stored.GetLatestAsync(projectId, null, 10));
        Assert.StartsWith("v1:", row.Text);
        Assert.InRange(row.Text.Length, 1, 8100);

        Assert.Equal([longest], await ReadAsync(new MsmOptions { JwtSigningKey = signingKey, DataProtectionKey = TestSecrets.Get("data") }));
        Assert.DoesNotContain(longest, await ReadAsync(new MsmOptions { JwtSigningKey = TestSecrets.Get("other") }));
    }

    [Fact]
    public async Task Mentions_ReachTheMembersThatAreNamed_InTheChatAndOnTasks()
    {
        var projectId = await CreateProjectAsync();
        var service = new ProjectMessageService(new InMemoryProjectMessageRepository(), _projects, _plan, _published, Options.Create(new MsmOptions()), _time);
        var task = await _plan.AddAsync(new ProjectPlanItemEntity { ProjectId = projectId, Title = "Login" });

        foreach (var itemId in new Guid?[] { null, task.Id })
        {
            await service.PostAsync(projectId, _ids[Owner], Owner, "owner", new PostMessageRequestDto(" Hi @Ann, please check", itemId));
            var message = Assert.Single((await service.GetAsync(projectId, itemId, _ids[Ann], Ann)).Value!);
            Assert.True(message.IsMentioned(Ann));
            Assert.False(message.IsMentioned(Owner));
            Assert.Equal("@Ann", message.Text.Substring(message.Mentions[0].Start, message.Mentions[0].Length));
            Assert.True(_published.Messages[^1].Message.IsMentioned(Ann));
        }
    }

    [Theory]
    [InlineData("@Ann Dev and @bob@x.test", "ann.dev@x.test|bob@x.test")]
    [InlineData("@ann: hi", "ann@x.test")]
    [InlineData("@Annabel, mail me at me@ann or @Gone @", "")]
    [InlineData("\u064a\u0627 @\u0633\u0627\u0631\u0629\u060c \u0634\u0648\u0641\u064a", "sara@x.test")]
    [InlineData("@Sam", "sam1@x.test,sam2@x.test")]
    public void FindMentions_ReadsFullNamesAndEmails(string text, string expected)
    {
        ProjectMemberEntity Member(string email, string? name, string status = "Active") => new() { Email = email, DisplayName = name, Status = status };
        var mentions = MentionHelper.FindMentions(text,
        [
            Member("ann@x.test", "Ann"), Member("ann.dev@x.test", "Ann Dev"), Member("bob@x.test", null), Member("sara@x.test", "\u0633\u0627\u0631\u0629"),
            Member("sam1@x.test", "Sam"), Member("sam2@x.test", "sam"), Member("gone@x.test", "Gone", "Invited")
        ]);
        Assert.Equal(expected, string.Join('|', mentions.Select(m => string.Join(',', m.Emails))));
    }

    [Fact]
    public async Task Assignment_NotifiesOnlyTheNewAssignee_AndNotThePersonWhoDidIt()
    {
        var projectId = await CreateProjectAsync();
        var service = new ProjectPlanService(_plan, _projects, _developers, _published, _time);
        Task CreateAsync(string? assignee) => service.CreateItemAsync(
            projectId, _ids[Owner], Owner, false, new CreatePlanItemRequestDto("Login", null, null, "Medium", assignee));
        async Task<int> CountAfterUpdateAsync(UpdatePlanItemRequestDto request)
        {
            var item = (await _plan.GetByProjectAsync(projectId)).Single(i => i.AssigneeEmail == Ann);
            Assert.True((await service.UpdateItemAsync(projectId, item.Id, _ids[Owner], Owner, "owner", false, request)).IsSuccess);
            return _published.Assignments.Count;
        }

        await CreateAsync(null);
        await CreateAsync(Owner);
        await CreateAsync(Invited);
        Assert.Empty(_published.Assignments);

        await CreateAsync(Ann);
        var (assignment, assigneeId) = Assert.Single(_published.Assignments);
        Assert.Equal(("Shop", "Login", "owner", _ids[Ann]), (assignment.ProjectName, assignment.Title, assignment.AssignedBy, assigneeId));

        Assert.Equal(1, await CountAfterUpdateAsync(new UpdatePlanItemRequestDto(null, Ann, null, null)));
        Assert.Equal(1, await CountAfterUpdateAsync(new UpdatePlanItemRequestDto(null, null, null, null, "Sign in")));
        Assert.Equal(1, await CountAfterUpdateAsync(new UpdatePlanItemRequestDto(null, Owner, null, null)));

        var mine = (await _plan.GetByProjectAsync(projectId)).First(i => i.AssigneeEmail == Owner);
        await service.UpdateItemAsync(projectId, mine.Id, _ids[Owner], Owner, "owner", false, new UpdatePlanItemRequestDto(null, Ann, null, null));
        Assert.Equal(2, _published.Assignments.Count);
    }

    private sealed class RecordingPublisher : ITeamNotificationPublisher
    {
        public List<(TaskAssignedDto Assignment, Guid AssigneeId)> Assignments { get; } = [];
        public List<(ProjectMessageDto Message, IReadOnlyCollection<Guid> Readers)> Messages { get; } = [];

        public Task PublishTaskAssignedAsync(TaskAssignedDto assignment, Guid assigneeId, CancellationToken cancellationToken = default)
        {
            Assignments.Add((assignment, assigneeId));
            return Task.CompletedTask;
        }

        public Task PublishMessagePostedAsync(ProjectMessageDto message, IReadOnlyCollection<Guid> readerIds, CancellationToken cancellationToken = default)
        {
            Messages.Add((message, readerIds));
            return Task.CompletedTask;
        }

        public Task PublishActivityUpdatedAsync(DeveloperActivitySummaryDto activity, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task PublishTaskClaimedAsync(TaskClaimResponseDto claim, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task PublishDevOpsEventAsync(ContextItemDto item, string repositoryName, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task PublishPlanItemUpdatedAsync(PlanItemDto item, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task PublishDiagramsChangedAsync(Guid projectId, string repositoryName, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task PublishMemberJoinedAsync(ProjectMemberEventDto memberEvent, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
}
