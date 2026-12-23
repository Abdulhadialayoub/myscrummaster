using System.Security.Claims;
using System.Text;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MSM.BL.Concrete;
using MSM.BL.Options;
using MSM.BL.Validators;
using MSM.COMMON.Dtos;
using MSM.COMMON.Enums;
using MSM.DAL.Concrete.InMemory;
using MSM.DAL.Entities;
using MSM.UI.Controllers;
using MSM.UI.Security;
using Xunit;

namespace MSM.Tests;

public class ApiSecurityTests
{
    [Fact]
    public void EveryController_LimitsRequests_ExceptHealthChecks()
    {
        var unlimited = typeof(AuthController).Assembly.GetTypes()
            .Where(type => type.IsSubclassOf(typeof(ControllerBase)) && !type.IsAbstract)
            .Where(type => !type.IsDefined(typeof(EnableRateLimitingAttribute), inherit: true))
            .Select(type => type.Name);

        Assert.Equal([nameof(HealthController)], unlimited);
    }

    [Fact]
    public async Task TeamController_OverridesSpoofedEmailWithAuthenticatedUserEmail()
    {
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 12, 8, 16, 0, 0, TimeSpan.Zero));
        var options = Options.Create(new MsmOptions());
        var store = new InMemoryActiveWorkStore(options, time);
        var devs = new InMemoryDeveloperRepository();
        var events = new InMemoryRepositoryEventRepository();
        var claimsRepo = new InMemoryTaskClaimRepository();
        var projectsRepo = new InMemoryProjectRepository();
        var planRepo = new InMemoryProjectPlanRepository();
        var planService = new ProjectPlanService(planRepo, projectsRepo, devs, new NullTeamNotificationPublisher(), time);

        var userId = Guid.NewGuid();
        var projectId = Guid.NewGuid();
        await projectsRepo.CreateProjectAsync(
            new ProjectEntity
            {
                Id = projectId,
                Name = "MyScrumMaster",
                RepositoryName = "MyScrumMasterApi",
                InviteCode = "MSM-TEST-1234",
                CreatedByDeveloperId = userId,
                CreatedAtUtc = time.GetUtcNow().UtcDateTime
            },
            new ProjectMemberEntity
            {
                Id = Guid.NewGuid(),
                ProjectId = projectId,
                DeveloperId = userId,
                Email = "real.user@company.com",
                DisplayName = "Real User",
                Role = "Owner",
                Status = "Active",
                JoinedAtUtc = time.GetUtcNow().UtcDateTime
            });

        var controller = new TeamController(
            store,
            new OverlapEngine(store),
            new ContextService(store, events),
            planService,
            projectsRepo,
            devs,
            new TaskClaimService(claimsRepo, devs, store, new NullTeamNotificationPublisher(), options, time),
            new NullTeamNotificationPublisher(),
            time,
            new DeveloperHeartbeatValidator(),
            new TaskClaimRequestValidator(),
            new OverlapCheckRequestValidator(),
            new ContextRequestValidator(),
            new UpdatePlanItemRequestValidator(),
            new ImportMarkdownPlanRequestValidator());

        var identity = new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
            new Claim(ClaimTypes.Email, "real.user@company.com"),
            new Claim(ClaimTypes.Name, "Real User"),
            new Claim(ClaimTypes.Role, "Developer")
        ], "PAT");

        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identity) }
        };

        var actionResult = await controller.PostHeartbeat(
            new DeveloperHeartbeatDto(
                "spoofed.boss@company.com",
                "Fake Name",
                "MyScrumMasterApi",
                "feature/auth",
                [new ActiveFileDto("Services/AuthService.cs", time.GetUtcNow().UtcDateTime, false)],
                time.GetUtcNow().UtcDateTime),
            CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(actionResult.Result);
        var summary = Assert.IsType<DeveloperActivitySummaryDto>(ok.Value);
        Assert.Equal("real.user@company.com", summary.DeveloperEmail);
        Assert.Equal("Real User", summary.DeveloperName);
    }

    [Fact]
    public async Task TeamController_BlocksNonMemberFromAccessingAnotherRepository()
    {
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 12, 8, 16, 0, 0, TimeSpan.Zero));
        var options = Options.Create(new MsmOptions());
        var store = new InMemoryActiveWorkStore(options, time);
        var devs = new InMemoryDeveloperRepository();
        var events = new InMemoryRepositoryEventRepository();
        var claimsRepo = new InMemoryTaskClaimRepository();
        var projectsRepo = new InMemoryProjectRepository();
        var planRepo = new InMemoryProjectPlanRepository();
        var planService = new ProjectPlanService(planRepo, projectsRepo, devs, new NullTeamNotificationPublisher(), time);

        await store.RecordHeartbeatAsync(new DeveloperHeartbeatDto(
            "secret.dev@company.com",
            "Secret Dev",
            "SecretRepo",
            "main",
            [],
            time.GetUtcNow().UtcDateTime));

        var controller = new TeamController(
            store,
            new OverlapEngine(store),
            new ContextService(store, events),
            planService,
            projectsRepo,
            devs,
            new TaskClaimService(claimsRepo, devs, store, new NullTeamNotificationPublisher(), options, time),
            new NullTeamNotificationPublisher(),
            time,
            new DeveloperHeartbeatValidator(),
            new TaskClaimRequestValidator(),
            new OverlapCheckRequestValidator(),
            new ContextRequestValidator(),
            new UpdatePlanItemRequestValidator(),
            new ImportMarkdownPlanRequestValidator());

        var outsiderId = Guid.NewGuid();
        var identity = new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, outsiderId.ToString()),
            new Claim(ClaimTypes.Email, "outsider@company.com"),
            new Claim(ClaimTypes.Name, "Outsider"),
            new Claim(ClaimTypes.Role, "Developer")
        ], "PAT");

        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identity) }
        };

        var heartbeatResult = await controller.PostHeartbeat(
            new DeveloperHeartbeatDto("outsider@company.com", "Outsider", "SecretRepo", "main", [], time.GetUtcNow().UtcDateTime),
            CancellationToken.None);
        var forbidden = Assert.IsType<ObjectResult>(heartbeatResult.Result);
        Assert.Equal(StatusCodes.Status403Forbidden, forbidden.StatusCode);

        var repoActivityResult = await controller.GetTeamActivity("SecretRepo", null, CancellationToken.None);
        var forbiddenActivity = Assert.IsType<ObjectResult>(repoActivityResult.Result);
        Assert.Equal(StatusCodes.Status403Forbidden, forbiddenActivity.StatusCode);

        var allActivityResult = await controller.GetTeamActivity(null, null, CancellationToken.None);
        var okAll = Assert.IsType<OkObjectResult>(allActivityResult.Result);
        var activityDto = Assert.IsType<TeamActivityResponseDto>(okAll.Value);
        Assert.Empty(activityDto.ActiveDevelopers);
    }

    [Fact]
    public async Task WebhookAuthMiddleware_EnforcesWebhookSecretAndAcceptsBasicOrHeader()
    {
        var called = false;
        var middleware = new WebhookAuthMiddleware(_ =>
        {
            called = true;
            return Task.CompletedTask;
        });

        var options = Options.Create(new MsmOptions { WebhookSecret = TestSecrets.Get("webhook") });
        var devEnv = new TestHostEnvironment { EnvironmentName = Environments.Development };

        // 1. Missing secret -> 401
        var unauthCtx = new DefaultHttpContext();
        unauthCtx.Request.Path = "/api/webhooks/azure-devops";
        await middleware.InvokeAsync(unauthCtx, options, devEnv);
        Assert.Equal(StatusCodes.Status401Unauthorized, unauthCtx.Response.StatusCode);
        Assert.False(called);

        // 2. Header secret -> passes
        called = false;
        var headerCtx = new DefaultHttpContext();
        headerCtx.Request.Path = "/api/webhooks/azure-devops";
        headerCtx.Request.Headers[WebhookAuthMiddleware.WebhookSecretHeaderName] = TestSecrets.Get("webhook");
        await middleware.InvokeAsync(headerCtx, options, devEnv);
        Assert.True(called);

        // 3. Azure DevOps Basic Auth password -> passes
        called = false;
        var basicCtx = new DefaultHttpContext();
        basicCtx.Request.Path = "/api/webhooks/azure-devops";
        var encoded = Convert.ToBase64String(Encoding.UTF8.GetBytes($"azure-devops:{TestSecrets.Get("webhook")}"));
        basicCtx.Request.Headers.Authorization = $"Basic {encoded}";
        await middleware.InvokeAsync(basicCtx, options, devEnv);
        Assert.True(called);

        // 4. Empty secret in Production -> 503 fail closed
        called = false;
        var prodEnv = new TestHostEnvironment { EnvironmentName = Environments.Production };
        var prodCtx = new DefaultHttpContext();
        prodCtx.Request.Path = "/api/webhooks/azure-devops";
        await middleware.InvokeAsync(prodCtx, Options.Create(new MsmOptions { WebhookSecret = "" }), prodEnv);
        Assert.Equal(StatusCodes.Status503ServiceUnavailable, prodCtx.Response.StatusCode);
        Assert.False(called);
    }

    [Fact]
    public void MsmOptions_ValidateForEnvironment_RejectsUnsafeProductionDefaults()
    {
        var defaultKeyOptions = new MsmOptions();
        defaultKeyOptions.ValidateForEnvironment(isProduction: false);
        Assert.Throws<InvalidOperationException>(() => defaultKeyOptions.ValidateForEnvironment(isProduction: true));

        var shortKeyOptions = new MsmOptions { JwtSigningKey = "short" };
        Assert.Throws<InvalidOperationException>(() => shortKeyOptions.ValidateForEnvironment(isProduction: true));

        var defaultAdminOptions = new MsmOptions
        {
            JwtSigningKey = TestSecrets.Get("production-signing-key"),
            SeedDefaultAdmin = true
        };
        Assert.Throws<InvalidOperationException>(() => defaultAdminOptions.ValidateForEnvironment(isProduction: true));

        var validProductionOptions = new MsmOptions
        {
            JwtSigningKey = TestSecrets.Get("production-signing-key"),
            SeedDefaultAdmin = false
        };
        validProductionOptions.ValidateForEnvironment(isProduction: true);

        validProductionOptions.PublicUrl = "https://api.example.com";
        validProductionOptions.WebsiteUrl = "https://www.example.com";
        validProductionOptions.ValidateForEnvironment(isProduction: true);

        // The API address itself would redirect visitors in a loop.
        validProductionOptions.WebsiteUrl = "https://api.example.com/";
        Assert.Throws<InvalidOperationException>(() => validProductionOptions.ValidateForEnvironment(isProduction: true));
    }

    [Fact]
    public async Task PersonalAccessTokenAuthHandler_ValidatesPatAndSharedApiKey()
    {
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 12, 8, 16, 0, 0, TimeSpan.Zero));
        var devs = new InMemoryDeveloperRepository();
        var pats = new InMemoryPersonalAccessTokenRepository();
        var msmOpts = new MsmOptions
        {
            JwtSigningKey = TestSecrets.Get("signing-key"),
            ApiKey = TestSecrets.Get("api-key")
        };
        var options = Options.Create(msmOpts);
        var auth = new AuthService(
            devs,
            pats,
            new InMemoryPasswordResetRepository(),
            new FakeEmailSender(),
            options,
            Options.Create(new SmtpOptions { AllowDevPreviewCode = true }),
            time);

        var reg = (await auth.RegisterAsync(new RegisterRequestDto("pat@company.com", TestSecrets.Get("user"), "PAT User"))).Value!;
        var createdPat = (await auth.CreatePatAsync(reg.User.Id, new CreatePatRequestDto("CLI", 30))).Value!;

        var scheme = new AuthenticationScheme(PersonalAccessTokenAuthHandler.SchemeName, null, typeof(PersonalAccessTokenAuthHandler));
        var monitor = new StaticOptionsMonitor<AuthenticationSchemeOptions>(new AuthenticationSchemeOptions());

        // 1. Valid PAT succeeds
        var handler1 = new PersonalAccessTokenAuthHandler(monitor, NullLoggerFactory.Instance, UrlEncoder.Default, auth, options);
        var ctx1 = new DefaultHttpContext();
        ctx1.Request.Headers.Authorization = $"Bearer {createdPat.PlainTextToken}";
        await handler1.InitializeAsync(scheme, ctx1);
        var res1 = await handler1.AuthenticateAsync();
        Assert.True(res1.Succeeded);
        Assert.Equal("pat@company.com", res1.Principal?.FindFirstValue(ClaimTypes.Email));

        // 2. Invalid PAT fails
        var handler2 = new PersonalAccessTokenAuthHandler(monitor, NullLoggerFactory.Instance, UrlEncoder.Default, auth, options);
        var ctx2 = new DefaultHttpContext();
        ctx2.Request.Headers.Authorization = "Bearer msm_pat_invalid_token";
        await handler2.InitializeAsync(scheme, ctx2);
        var res2 = await handler2.AuthenticateAsync();
        Assert.False(res2.Succeeded);

        // 3. Valid shared API key succeeds with auth_method=shared_api_key
        var handler3 = new PersonalAccessTokenAuthHandler(monitor, NullLoggerFactory.Instance, UrlEncoder.Default, auth, options);
        var ctx3 = new DefaultHttpContext();
        ctx3.Request.Headers[PersonalAccessTokenAuthHandler.ApiKeyHeaderName] = TestSecrets.Get("api-key");
        await handler3.InitializeAsync(scheme, ctx3);
        var res3 = await handler3.AuthenticateAsync();
        Assert.True(res3.Succeeded);
        Assert.Equal("shared_api_key", res3.Principal?.FindFirstValue("auth_method"));
    }

    [Fact]
    public async Task ContextService_RanksRelevantEventsAndSurvivesMalformedChangedFilesJson()
    {
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 12, 8, 16, 0, 0, TimeSpan.Zero));
        var store = new InMemoryActiveWorkStore(Options.Create(new MsmOptions()), time);
        var events = new InMemoryRepositoryEventRepository();
        var now = time.GetUtcNow().UtcDateTime;

        await events.AddAsync(new RepositoryActivityEventEntity
        {
            Id = Guid.NewGuid(),
            RepositoryName = "MyScrumMasterApi",
            EventType = DevOpsEventType.GitPush,
            Title = "Fix AuthService login",
            Summary = "JWT token refresh",
            ChangedFilesJson = "not-valid-json",
            OccurredAtUtc = now.AddMinutes(-5),
            CreatedAtUtc = now
        });

        var svc = new ContextService(store, events);
        var ctx = await svc.GetContextAsync(new ContextRequestDto("MyScrumMasterApi", "auth login", ["Services/AuthService.cs"]));

        Assert.Single(ctx.HistoricalContext);
        Assert.Empty(ctx.HistoricalContext[0].RelatedFiles);
    }

    private sealed class StaticOptionsMonitor<T>(T currentValue) : IOptionsMonitor<T>
    {
        public T CurrentValue => currentValue;
        public T Get(string? name) => currentValue;
        public IDisposable? OnChange(Action<T, string?> listener) => null;
    }

    private sealed class TestHostEnvironment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Development;
        public string ApplicationName { get; set; } = "MSM.Tests";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
