using Microsoft.Extensions.Options;
using MSM.BL.Concrete;
using MSM.BL.Options;
using MSM.BL.Validators;
using MSM.COMMON.Dtos;
using MSM.COMMON.Enums;
using MSM.COMMON.Errors;
using MSM.DAL.Concrete.InMemory;
using Xunit;

namespace MSM.Tests;

public class ProjectPlanServiceTests
{
    private static (ProjectPlanService PlanService, ProjectService ProjectService, AuthService AuthService) CreateSut()
    {
        var devs = new InMemoryDeveloperRepository();
        var pats = new InMemoryPersonalAccessTokenRepository();
        var projectsRepo = new InMemoryProjectRepository();
        var planRepo = new InMemoryProjectPlanRepository();
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 12, 8, 19, 0, 0, TimeSpan.Zero));
        var options = Options.Create(new BrainOptions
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
        var projects = new ProjectService(projectsRepo, devs, new NullBrainNotificationPublisher(), new InMemoryActiveWorkStore(options, time), options, time);
        var plan = new ProjectPlanService(planRepo, projectsRepo, devs, new NullBrainNotificationPublisher(), time);
        return (plan, projects, auth);
    }

    [Fact]
    public async Task CreateImportAndTransitionStatus_WorksEndToEnd()
    {
        var (planService, projectService, authService) = CreateSut();
        var owner = (await authService.RegisterAsync(new RegisterRequestDto("owner@company.com", TestSecrets.Get("user"), "Owner"))).Value!;
        var project = (await projectService.CreateProjectAsync(
            owner.User.Id,
            owner.User.Email,
            owner.User.DisplayName,
            new CreateProjectRequestDto("Brain", "MyScrumMasterApi", null))).Value!;

        var createdResult = await planService.CreateItemAsync(
            project.Id,
            owner.User.Id,
            owner.User.Email,
            isGlobalAdmin: false,
            new CreatePlanItemRequestDto(
                "Implement Order Cancellation",
                "Cancel pending orders safely",
                "Must restore stock",
                "High",
                null,
                "feature/order-cancel",
                ["Services/OrderService.cs"]));

        Assert.True(createdResult.IsSuccess);
        var created = createdResult.Value!;
        Assert.Equal(PlanItemStatus.Todo, created.Status);
        Assert.Equal("High", created.Priority);

        var updatedResult = await planService.UpdateItemAsync(
            project.Id,
            created.Id,
            owner.User.Id,
            "dev@company.com",
            "Dev",
            isGlobalAdmin: false,
            new UpdatePlanItemRequestDto(PlanItemStatus.InProgress, null, "feature/order-cancel", null));

        Assert.True(updatedResult.IsSuccess);
        var updated = updatedResult.Value!;
        Assert.Equal(PlanItemStatus.InProgress, updated.Status);
        Assert.Equal("dev@company.com", updated.AssigneeEmail);

        var outsiderResult = await planService.UpdateItemAsync(
            project.Id,
            created.Id,
            owner.User.Id,
            owner.User.Email,
            "Owner",
            isGlobalAdmin: false,
            new UpdatePlanItemRequestDto(null, "outsider@company.com", null, null));
        Assert.Equal(400, outsiderResult.Error!.StatusCode);

        const string markdown = """
        # Sprint Checklist
        - [ ] Add Redis health check
        - [x] Setup SignalR hub
        """;
        var importedResult = await planService.ImportFromMarkdownAsync(
            project.Id,
            owner.User.Id,
            owner.User.Email,
            isGlobalAdmin: false,
            markdown);

        Assert.True(importedResult.IsSuccess);
        var imported = importedResult.Value!;
        Assert.Equal(2, imported.Count);
        Assert.Contains(imported, i => i.Title == "Add Redis health check" && i.Status == PlanItemStatus.Todo);
        Assert.Contains(imported, i => i.Title == "Setup SignalR hub" && i.Status == PlanItemStatus.Done);

        var byRepo = await planService.GetPlanByRepositoryAsync("MyScrumMasterApi");
        Assert.Equal(3, byRepo.Count);
    }

    [Fact]
    public async Task ImportFromMarkdown_ParsesHeadings_Priorities_InProgress_AndBacktickFiles()
    {
        var (planService, projectService, authService) = CreateSut();
        var owner = (await authService.RegisterAsync(new RegisterRequestDto("md@company.com", TestSecrets.Get("user"), "Owner"))).Value!;
        var project = (await projectService.CreateProjectAsync(
            owner.User.Id,
            owner.User.Email,
            owner.User.DisplayName,
            new CreateProjectRequestDto("Brain", "MyScrumMasterApi", null))).Value!;

        const string markdown = """
        ## Backend API
        - [/] [Critical] Auth 2FA TOTP verification `Services/AuthService.cs`
        - [ ] [High] Profile update endpoint `Controllers/AuthController.cs` `Dtos/AuthDtos.cs`
        - [x] [Low] Health check endpoint
        """;

        var result = await planService.ImportFromMarkdownAsync(
            project.Id,
            owner.User.Id,
            owner.User.Email,
            isGlobalAdmin: false,
            markdown);

        Assert.True(result.IsSuccess);
        var imported = result.Value!;
        Assert.Equal(3, imported.Count);

        var first = imported[0];
        Assert.Equal(PlanItemStatus.InProgress, first.Status);
        Assert.Equal("Critical", first.Priority);
        Assert.Equal("Backend API", first.Section);
        Assert.Null(first.Milestone);
        Assert.DoesNotContain("[Critical]", first.Title, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(["Services/AuthService.cs"], first.TargetFiles);

        var second = imported[1];
        Assert.Equal(PlanItemStatus.Todo, second.Status);
        Assert.Equal("High", second.Priority);
        Assert.Equal(["Controllers/AuthController.cs", "Dtos/AuthDtos.cs"], second.TargetFiles);

        var third = imported[2];
        Assert.Equal(PlanItemStatus.Done, third.Status);
        Assert.Equal("Low", third.Priority);
        Assert.Empty(third.TargetFiles);
    }

    [Fact]
    public async Task ResyncingPlanFile_UpdatesTasksWithoutDuplicatesOrLosingBoardProgress()
    {
        var (planService, projectService, _) = CreateSut();
        var ownerId = Guid.NewGuid();
        const string email = "owner@company.com";
        var project = (await projectService.CreateProjectAsync(
            ownerId, email, "Owner", new CreateProjectRequestDto("Shop", "shop", null))).Value!;
        async Task<List<PlanItemDto>> SyncAsync(string markdown)
            => (await planService.ImportFromMarkdownAsync(project.Id, ownerId, email, false, markdown)).Value!;

        var first = await SyncAsync("""
            ## Milestone: Login
            ### Backend
            - [ ] [High] Write tests
            ### Frontend
            - [ ] Write tests
            - [ ] Login page
            ## Notes
            - [ ] Unrelated
            """);

        Assert.Equal(4, first.Count);
        Assert.Equal(("Login", "Backend"), (first[0].Milestone, first[0].Section));
        Assert.Equal(("Login", "Frontend"), (first[1].Milestone, first[1].Section));
        Assert.Equal((null, "Notes"), (first[3].Milestone, first[3].Section));

        await planService.UpdateItemAsync(project.Id, first[0].Id, ownerId, email, "Owner", false,
            new UpdatePlanItemRequestDto(PlanItemStatus.InReview, null, null, null));

        // Untagged and unchecked on the second sync; "Login page" moved to another milestone and finished.
        var second = await SyncAsync("""
            ## Milestone: Login
            ### Backend
            - [ ] Write tests
            ### Frontend
            - [ ] Write tests
            ## Milestone 2: Polish
            ### Frontend
            - [x] Login page
            """);

        Assert.Equal([first[0].Id, first[1].Id, first[2].Id], second.Select(i => i.Id));
        Assert.Equal((PlanItemStatus.InReview, "High"), (second[0].Status, second[0].Priority));
        Assert.Equal((PlanItemStatus.Done, "Milestone 2: Polish"), (second[2].Status, second[2].Milestone));
        Assert.Equal(4, (await planService.GetPlanByRepositoryAsync("shop")).Count);
    }

    [Fact]
    public async Task UpdateItem_RejectsCrossProjectItemBeforeMutating()
    {
        var (planService, projectService, authService) = CreateSut();
        var userA = (await authService.RegisterAsync(new RegisterRequestDto("a@company.com", TestSecrets.Get("user"), "User A"))).Value!;
        var userB = (await authService.RegisterAsync(new RegisterRequestDto("b@company.com", TestSecrets.Get("user"), "User B"))).Value!;

        var projectA = (await projectService.CreateProjectAsync(
            userA.User.Id, userA.User.Email, userA.User.DisplayName,
            new CreateProjectRequestDto("ProjA", "repo-a", null))).Value!;
        var projectB = (await projectService.CreateProjectAsync(
            userB.User.Id, userB.User.Email, userB.User.DisplayName,
            new CreateProjectRequestDto("ProjB", "repo-b", null))).Value!;

        var itemB = (await planService.CreateItemAsync(
            projectB.Id, userB.User.Id, userB.User.Email, isGlobalAdmin: false,
            new CreatePlanItemRequestDto("Secret Task", null, null, "High", null, null, null))).Value!;

        // User A passes their own projectA id with Project B's itemId -> must fail 404 WITHOUT modifying itemB
        var attackResult = await planService.UpdateItemAsync(
            projectA.Id,
            itemB.Id,
            userA.User.Id,
            userA.User.Email,
            userA.User.DisplayName,
            isGlobalAdmin: false,
            new UpdatePlanItemRequestDto(PlanItemStatus.Done, null, null, null, Title: "Hacked"));

        Assert.False(attackResult.IsSuccess);
        Assert.Equal(404, attackResult.Error?.StatusCode);
        Assert.Equal(ApiErrorCodes.PlanItemNotFound, attackResult.Error?.ErrorCode);

        // Verify itemB was NOT mutated
        var planB = (await planService.GetPlanByProjectAsync(projectB.Id, userB.User.Id, userB.User.Email, isGlobalAdmin: false)).Value!;
        Assert.Equal("Secret Task", planB[0].Title);
        Assert.Equal(PlanItemStatus.Todo, planB[0].Status);
    }

    [Fact]
    public async Task UpdatePlanItemValidator_RejectsUnsafeUrlsAndInvalidStatus()
    {
        var validator = new UpdatePlanItemRequestValidator();

        var unsafePr = await validator.ValidateAsync(
            new UpdatePlanItemRequestDto(null, null, null, "javascript:alert(1)"));
        Assert.False(unsafePr.IsValid);

        var dataPr = await validator.ValidateAsync(
            new UpdatePlanItemRequestDto(null, null, null, "data:text/html,<script>alert(1)</script>"));
        Assert.False(dataPr.IsValid);

        var badStatus = await validator.ValidateAsync(
            new UpdatePlanItemRequestDto((PlanItemStatus)999, null, null, null));
        Assert.False(badStatus.IsValid);

        var valid = await validator.ValidateAsync(
            new UpdatePlanItemRequestDto(PlanItemStatus.InReview, "dev@company.com", "feature/fix", "https://dev.azure.com/org/proj/_git/repo/pullrequest/1", Title: "Valid Title"));
        Assert.True(valid.IsValid);
    }
}
