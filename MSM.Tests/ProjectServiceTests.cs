using Microsoft.Extensions.Options;
using MSM.BL.Abstract;
using MSM.BL.Concrete;
using MSM.BL.Options;
using MSM.BL.Validators;
using MSM.COMMON.Dtos;
using MSM.COMMON.Errors;
using MSM.COMMON.Results;
using MSM.DAL.Concrete.InMemory;
using Xunit;

namespace MSM.Tests;

public class ProjectServiceTests
{
    private static (ProjectService Projects, AuthService Auth, InMemoryDeveloperRepository Devs, InMemoryProjectRepository ProjectsRepo) CreateSut(
        ITeamNotificationPublisher? publisher = null,
        IActiveWorkStore? work = null)
    {
        var devs = new InMemoryDeveloperRepository();
        var pats = new InMemoryPersonalAccessTokenRepository();
        var projectsRepo = new InMemoryProjectRepository();
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 12, 8, 18, 0, 0, TimeSpan.Zero));
        var options = Options.Create(new MsmOptions
        {
            JwtSigningKey = TestSecrets.Get("signing-key")
        });
        var auth = new AuthService(
            devs,
            pats,
            new InMemoryPasswordResetRepository(),
            new FakeEmailSender(),
            options,
            Options.Create(new SmtpOptions { AllowDevPreviewCode = true }),
            time);
        var projectService = new ProjectService(projectsRepo, devs, publisher ?? new NullTeamNotificationPublisher(), work ?? new InMemoryActiveWorkStore(options, time), options, time);
        return (projectService, auth, devs, projectsRepo);
    }

    [Fact]
    public async Task CreateProject_SetsCreatorAsOwner_AndGeneratesInviteCode()
    {
        var (projects, auth, _, _) = CreateSut();
        var owner = (await auth.RegisterAsync(new RegisterRequestDto("owner@company.com", TestSecrets.Get("user"), "Owner"))).Value!;

        var created = (await projects.CreateProjectAsync(
            owner.User.Id,
            owner.User.Email,
            owner.User.DisplayName,
            new CreateProjectRequestDto("MyScrumMaster", "MyScrumMasterApi", "Core repo"))).Value!;

        Assert.Equal("MyScrumMaster", created.Name);
        Assert.Equal("Owner", created.CurrentUserRole);
        Assert.StartsWith("MSM-", created.InviteCode);
        Assert.Single(created.Members);
        Assert.Equal("Active", created.Members[0].Status);
    }

    [Theory]
    [InlineData("secret-repo")]
    [InlineData("  SECRET-Repo ")]
    public async Task CreateProject_RejectsRepositoryLinkedToAnotherProject(string repositoryName)
    {
        var (projects, _, _, _) = CreateSut();
        var first = await projects.CreateProjectAsync(
            Guid.NewGuid(), "alice@company.com", "Alice", new CreateProjectRequestDto("Secret", "secret-repo", null));
        Assert.True(first.IsSuccess);

        var outsiderId = Guid.NewGuid();
        var second = await projects.CreateProjectAsync(
            outsiderId, "mallory@company.com", "Mallory", new CreateProjectRequestDto("Fake", repositoryName, null));

        Assert.False(second.IsSuccess);
        Assert.Equal(409, second.Error?.StatusCode);
        Assert.Equal(ApiErrorCodes.ProjectRepositoryTaken, second.Error?.ErrorCode);
        Assert.Empty(await projects.GetMyProjectsAsync(outsiderId, "mallory@company.com", "Mallory"));
    }

    [Fact]
    public async Task InviteUnregisteredEmail_CreatesInvitedMember_AndActivatesWhenRegistered()
    {
        var (projects, auth, _, _) = CreateSut();
        var owner = (await auth.RegisterAsync(new RegisterRequestDto("owner@company.com", TestSecrets.Get("user"), "Owner"))).Value!;
        var created = (await projects.CreateProjectAsync(
            owner.User.Id,
            owner.User.Email,
            owner.User.DisplayName,
            new CreateProjectRequestDto("Payments", "payments-api", null))).Value!;

        var invitedResult = await projects.AddMemberAsync(
            created.Id,
            owner.User.Id,
            owner.User.Email,
            isGlobalAdmin: false,
            new AddProjectMemberRequestDto("friend@company.com", "Friend", "Maintainer"));

        Assert.True(invitedResult.IsSuccess);
        var invited = invitedResult.Value!;
        Assert.Equal("Invited", invited.Status);
        Assert.Equal("Maintainer", invited.Role);
        Assert.Null(invited.DeveloperId);

        // Friend registers later -> should NOT get automatic project access without the invite code
        var friend = (await auth.RegisterAsync(new RegisterRequestDto("friend@company.com", TestSecrets.Get("user"), "Friend"))).Value!;
        var projectsBeforeJoin = await projects.GetMyProjectsAsync(
            friend.User.Id,
            friend.User.Email,
            friend.User.DisplayName);
        Assert.Empty(projectsBeforeJoin);

        var deniedBeforeJoin = await projects.GetProjectDetailAsync(
            created.Id,
            friend.User.Id,
            friend.User.Email,
            isGlobalAdmin: false);
        Assert.False(deniedBeforeJoin.IsSuccess);
        Assert.Equal(403, deniedBeforeJoin.Error?.StatusCode);
        Assert.Equal(ApiErrorCodes.ProjectAccessDenied, deniedBeforeJoin.Error?.ErrorCode);

        // Friend joins with the project's invite code -> activates Invited record and preserves Maintainer role
        var joinedResult = await projects.JoinByInviteCodeAsync(
            friend.User.Id,
            friend.User.Email,
            friend.User.DisplayName,
            created.InviteCode);
        Assert.True(joinedResult.IsSuccess);
        Assert.Equal("Maintainer", joinedResult.Value!.CurrentUserRole);

        var friendProjects = await projects.GetMyProjectsAsync(
            friend.User.Id,
            friend.User.Email,
            friend.User.DisplayName);

        Assert.Single(friendProjects);
        Assert.Equal("Maintainer", friendProjects[0].CurrentUserRole);

        var detailResult = await projects.GetProjectDetailAsync(
            created.Id,
            friend.User.Id,
            friend.User.Email,
            isGlobalAdmin: false);
        Assert.True(detailResult.IsSuccess);
        var detail = detailResult.Value!;
        var linkedMember = detail.Members.First(m => m.Email == "friend@company.com");
        Assert.Equal("Active", linkedMember.Status);
        Assert.Equal("Maintainer", linkedMember.Role);
        Assert.Equal(friend.User.Id, linkedMember.DeveloperId);

        var missingResult = await projects.GetProjectDetailAsync(
            Guid.NewGuid(),
            friend.User.Id,
            friend.User.Email,
            isGlobalAdmin: false);
        Assert.False(missingResult.IsSuccess);
        Assert.Equal(404, missingResult.Error?.StatusCode);
        Assert.Equal(ApiErrorCodes.ProjectNotFound, missingResult.Error?.ErrorCode);
    }

    [Fact]
    public async Task JoinByInviteCode_AddsMember_AndEnforcesPermissionsAndLastOwnerGuard()
    {
        var (projects, auth, _, _) = CreateSut();
        var owner = (await auth.RegisterAsync(new RegisterRequestDto("owner@company.com", TestSecrets.Get("user"), "Owner"))).Value!;
        var member = (await auth.RegisterAsync(new RegisterRequestDto("member@company.com", TestSecrets.Get("user"), "Member"))).Value!;

        var created = (await projects.CreateProjectAsync(
            owner.User.Id,
            owner.User.Email,
            owner.User.DisplayName,
            new CreateProjectRequestDto("Orders", "orders-api", null))).Value!;

        var joinedResult = await projects.JoinByInviteCodeAsync(
            member.User.Id,
            member.User.Email,
            member.User.DisplayName,
            created.InviteCode);

        Assert.True(joinedResult.IsSuccess);
        var joined = joinedResult.Value!;
        Assert.Equal("Member", joined.CurrentUserRole);
        Assert.Equal(2, joined.Members.Count);

        // Regular Member cannot add others
        var forbiddenResult = await projects.AddMemberAsync(
            created.Id,
            member.User.Id,
            member.User.Email,
            isGlobalAdmin: false,
            new AddProjectMemberRequestDto("other@company.com", null, "Member"));
        Assert.False(forbiddenResult.IsSuccess);
        Assert.Equal(403, forbiddenResult.Error?.StatusCode);
        Assert.Equal(ApiErrorCodes.ProjectAccessDenied, forbiddenResult.Error?.ErrorCode);

        // Cannot remove the last Owner
        var ownerMemberId = joined.Members.First(m => m.Role == "Owner").Id;
        var conflictResult = await projects.RemoveMemberAsync(
            created.Id,
            ownerMemberId,
            owner.User.Id,
            owner.User.Email,
            isGlobalAdmin: true);
        Assert.False(conflictResult.IsSuccess);
        Assert.Equal(409, conflictResult.Error?.StatusCode);
        Assert.Equal(ApiErrorCodes.ProjectOwnerCannotBeRemoved, conflictResult.Error?.ErrorCode);
    }

    [Fact]
    public async Task Maintainer_CannotEscalateToOwner_ModifyOrRemoveOwner_AndLastOwnerCannotSelfDemote()
    {
        var (projects, auth, _, _) = CreateSut();
        var owner = (await auth.RegisterAsync(new RegisterRequestDto("owner@company.com", TestSecrets.Get("user"), "Owner"))).Value!;
        var maintainer = (await auth.RegisterAsync(new RegisterRequestDto("maint@company.com", TestSecrets.Get("user"), "Maintainer"))).Value!;

        var created = (await projects.CreateProjectAsync(
            owner.User.Id, owner.User.Email, owner.User.DisplayName,
            new CreateProjectRequestDto("Core", "core-api", null))).Value!;

        var addMaint = await projects.AddMemberAsync(
            created.Id, owner.User.Id, owner.User.Email, isGlobalAdmin: false,
            new AddProjectMemberRequestDto(maintainer.User.Email, "Maintainer", "Maintainer"));
        Assert.True(addMaint.IsSuccess);

        // An existing account also needs the invite code: anyone could have registered that email
        Assert.Equal("Invited", addMaint.Value!.Status);
        Assert.Empty(await projects.GetMyProjectsAsync(maintainer.User.Id, maintainer.User.Email, "Maintainer"));
        var joined = await projects.JoinByInviteCodeAsync(
            maintainer.User.Id, maintainer.User.Email, "Maintainer", created.InviteCode);
        Assert.Equal("Maintainer", joined.Value!.CurrentUserRole);

        // Saving an active member again keeps them active
        var saveAgain = await projects.AddMemberAsync(
            created.Id, owner.User.Id, owner.User.Email, isGlobalAdmin: false,
            new AddProjectMemberRequestDto(maintainer.User.Email, "Maintainer", "Maintainer"));
        Assert.Equal("Active", saveAgain.Value!.Status);

        // Only the Owner can delete the project
        var deleteByMaintainer = await projects.DeleteProjectAsync(
            created.Id, maintainer.User.Id, maintainer.User.Email, isGlobalAdmin: false);
        Assert.Equal(403, deleteByMaintainer.Error!.StatusCode);

        // Maintainer cannot promote self to Owner
        var escalate = await projects.AddMemberAsync(
            created.Id, maintainer.User.Id, maintainer.User.Email, isGlobalAdmin: false,
            new AddProjectMemberRequestDto(maintainer.User.Email, "Maintainer", "Owner"));
        Assert.False(escalate.IsSuccess);
        Assert.Equal(403, escalate.Error?.StatusCode);

        // Maintainer cannot demote Owner
        var demoteOwner = await projects.AddMemberAsync(
            created.Id, maintainer.User.Id, maintainer.User.Email, isGlobalAdmin: false,
            new AddProjectMemberRequestDto(owner.User.Email, "Owner", "Member"));
        Assert.False(demoteOwner.IsSuccess);
        Assert.Equal(403, demoteOwner.Error?.StatusCode);

        // Maintainer cannot remove Owner
        var ownerMemberId = created.Members.First(m => m.Role == "Owner").Id;
        var removeOwner = await projects.RemoveMemberAsync(
            created.Id, ownerMemberId, maintainer.User.Id, maintainer.User.Email, isGlobalAdmin: false);
        Assert.False(removeOwner.IsSuccess);
        Assert.Equal(403, removeOwner.Error?.StatusCode);

        // Last Owner cannot demote themselves
        var selfDemote = await projects.AddMemberAsync(
            created.Id, owner.User.Id, owner.User.Email, isGlobalAdmin: false,
            new AddProjectMemberRequestDto(owner.User.Email, "Owner", "Member"));
        Assert.False(selfDemote.IsSuccess);
        Assert.Equal(409, selfDemote.Error?.StatusCode);

        // The Owner deletes it, and the repository name can be used again
        Assert.True((await projects.DeleteProjectAsync(
            created.Id, owner.User.Id, owner.User.Email, isGlobalAdmin: false)).IsSuccess);
        Assert.Empty(await projects.GetMyProjectsAsync(owner.User.Id, owner.User.Email, "Owner"));
        Assert.True((await projects.CreateProjectAsync(
            maintainer.User.Id, maintainer.User.Email, "Maintainer",
            new CreateProjectRequestDto("Again", "core-api", null))).IsSuccess);
    }

    [Fact]
    public async Task UpdateAzureDevOpsConfig_EncryptsPatAtRest_AndValidatorBlocksSsrfUrls()
    {
        var (projects, auth, _, projectsRepo) = CreateSut();
        var owner = (await auth.RegisterAsync(new RegisterRequestDto("owner@company.com", TestSecrets.Get("user"), "Owner"))).Value!;
        var created = (await projects.CreateProjectAsync(
            owner.User.Id, owner.User.Email, owner.User.DisplayName,
            new CreateProjectRequestDto("Core", "core-api", null))).Value!;

        var saveResult = await projects.UpdateAzureDevOpsConfigAsync(
            created.Id, owner.User.Id, owner.User.Email, isGlobalAdmin: false,
            new AzureDevOpsConfigRequestDto("https://dev.azure.com/myorg", "MyProj", "core-api", TestSecrets.Get("azure-pat")));
        Assert.True(saveResult.IsSuccess);
        Assert.True(saveResult.Value!.HasPat);

        var entity = await projectsRepo.GetByIdAsync(created.Id);
        Assert.NotNull(entity?.AzureDevOpsPat);
        Assert.StartsWith("v1:", entity!.AzureDevOpsPat);
        Assert.DoesNotContain(TestSecrets.Get("azure-pat"), entity.AzureDevOpsPat);

        var validator = new AzureDevOpsConfigRequestValidator();
        Assert.False((await validator.ValidateAsync(new AzureDevOpsConfigRequestDto("http://dev.azure.com/org", "P", "R", null))).IsValid);
        Assert.False((await validator.ValidateAsync(new AzureDevOpsConfigRequestDto("https://127.0.0.1/org", "P", "R", null))).IsValid);
        Assert.False((await validator.ValidateAsync(new AzureDevOpsConfigRequestDto("https://169.254.169.254/latest/meta-data", "P", "R", null))).IsValid);
        Assert.False((await validator.ValidateAsync(new AzureDevOpsConfigRequestDto("https://localhost:8080/org", "P", "R", null))).IsValid);
        Assert.False((await validator.ValidateAsync(new AzureDevOpsConfigRequestDto("https://10.0.0.5/org", "P", "R", null))).IsValid);
        Assert.True((await validator.ValidateAsync(new AzureDevOpsConfigRequestDto("https://dev.azure.com/myorg", "P", "R", null))).IsValid);
    }

    [Fact]
    public async Task Leaving_NeedsNoApproval_RemovesTheActivity_AndTellsTheOthers()
    {
        var published = new RecordingPublisher();
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 12, 8, 18, 0, 0, TimeSpan.Zero));
        var work = new InMemoryActiveWorkStore(Options.Create(new MsmOptions()), time);
        var (projects, auth, _, _) = CreateSut(published, work);
        var owner = (await auth.RegisterAsync(new RegisterRequestDto("owner@company.com", TestSecrets.Get("user"), "Owner"))).Value!.User;
        var ann = (await auth.RegisterAsync(new RegisterRequestDto("ann@company.com", TestSecrets.Get("user"), "Ann"))).Value!.User;
        var bob = (await auth.RegisterAsync(new RegisterRequestDto("bob@company.com", TestSecrets.Get("user"), "Bob"))).Value!.User;
        var project = (await projects.CreateProjectAsync(owner.Id, owner.Email, "Owner", new CreateProjectRequestDto("Core", "core-api", null))).Value!;
        await projects.JoinByInviteCodeAsync(ann.Id, ann.Email, "Ann", project.InviteCode);
        var members = (await projects.JoinByInviteCodeAsync(bob.Id, bob.Email, "Bob", project.InviteCode)).Value!.Members;
        Guid MemberId(string email) => members.Single(m => m.Email == email).Id;
        await work.RecordHeartbeatAsync(new DeveloperHeartbeatDto(ann.Email, "Ann", "core-api", "main", [], time.GetUtcNow().UtcDateTime));

        // A member may remove only themselves.
        Assert.Equal(403, (await projects.RemoveMemberAsync(project.Id, MemberId(bob.Email), ann.Id, ann.Email, false)).Error!.StatusCode);
        Assert.Empty(published.Departures);

        Assert.True((await projects.RemoveMemberAsync(project.Id, MemberId(ann.Email), ann.Id, ann.Email, false)).IsSuccess);
        Assert.Empty(await projects.GetMyProjectsAsync(ann.Id, ann.Email, "Ann"));
        Assert.Empty(await work.GetActiveWorkAsync("core-api"));
        var (left, remaining) = Assert.Single(published.Departures);
        Assert.Equal(ann.Id, left.Member.DeveloperId);
        Assert.Null(left.RemovedBy);
        Assert.Equal(new[] { owner.Id, bob.Id }.Order(), remaining.Order());

        await projects.RemoveMemberAsync(project.Id, MemberId(bob.Email), owner.Id, owner.Email, false);
        Assert.Equal(owner.Email, published.Departures[1].Event.RemovedBy);
    }

    [Fact]
    public async Task LastOwner_CanLeaveOnlyAfterAnotherOwnerJoined()
    {
        var (projects, auth, _, _) = CreateSut();
        var owner = (await auth.RegisterAsync(new RegisterRequestDto("owner@company.com", TestSecrets.Get("user"), "Owner"))).Value!.User;
        var ann = (await auth.RegisterAsync(new RegisterRequestDto("ann@company.com", TestSecrets.Get("user"), "Ann"))).Value!.User;
        var project = (await projects.CreateProjectAsync(owner.Id, owner.Email, "Owner", new CreateProjectRequestDto("Core", "core-api", null))).Value!;
        Task<ServiceResult> LeaveAsync() => projects.RemoveMemberAsync(project.Id, project.Members.Single().Id, owner.Id, owner.Email, false);

        await projects.AddMemberAsync(project.Id, owner.Id, owner.Email, false, new AddProjectMemberRequestDto(ann.Email, "Ann", "Owner"));
        Assert.Equal(ApiErrorCodes.ProjectOwnerCannotBeRemoved, (await LeaveAsync()).Error!.ErrorCode);

        await projects.JoinByInviteCodeAsync(ann.Id, ann.Email, "Ann", project.InviteCode);
        Assert.True((await LeaveAsync()).IsSuccess);
        Assert.Equal("Owner", Assert.Single(await projects.GetMyProjectsAsync(ann.Id, ann.Email, "Ann")).CurrentUserRole);
    }
}
