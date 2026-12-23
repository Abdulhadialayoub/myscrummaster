using System.Security.Claims;
using System.Text.Json;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using MSM.BL.Abstract;
using MSM.BL.Concrete;
using MSM.BL.Helpers;
using MSM.BL.Options;
using MSM.COMMON.Dtos;
using MSM.COMMON.Enums;
using MSM.COMMON.Errors;
using MSM.COMMON.Results;
using MSM.DAL.Abstract;
using MSM.DAL.Entities;

namespace MSM.UI.Controllers;

[ApiController]
[Route("api/brain")]
[Authorize(Policy = "BrainAccess")]
[EnableRateLimiting("brain-api")]
public class BrainController(
    IActiveWorkStore activeWorkStore,
    IOverlapEngine overlapEngine,
    IContextService contextService,
    IProjectPlanService planService,
    IProjectRepository projectRepository,
    IDeveloperRepository developerRepository,
    IRepositoryEventRepository eventRepository,
    ITaskClaimRepository taskClaimRepository,
    IBrainNotificationPublisher notificationPublisher,
    IOptions<BrainOptions> brainOptions,
    IHostEnvironment environment,
    TimeProvider timeProvider,
    IValidator<DeveloperHeartbeatDto> heartbeatValidator,
    IValidator<TaskClaimRequestDto> taskClaimValidator,
    IValidator<OverlapCheckRequestDto> overlapValidator,
    IValidator<ContextRequestDto> contextValidator,
    IValidator<UpdatePlanItemRequestDto> updatePlanItemValidator,
    IValidator<ImportMarkdownPlanRequestDto> importPlanValidator) : MsmControllerBase
{
    [HttpPost("heartbeat")]
    public async Task<ActionResult<DeveloperActivitySummaryDto>> PostHeartbeat(
        [FromBody] DeveloperHeartbeatDto heartbeat,
        CancellationToken cancellationToken)
    {
        var (authEmail, authName) = GetAuthenticatedIdentity();
        var effectiveHeartbeat = string.IsNullOrWhiteSpace(authEmail)
            ? heartbeat
            : heartbeat with
            {
                DeveloperEmail = authEmail,
                DeveloperName = string.IsNullOrWhiteSpace(authName) ? heartbeat.DeveloperName : authName
            };

        var validationError = await ValidateRequestAsync(heartbeatValidator, effectiveHeartbeat, cancellationToken);
        if (validationError is not null)
            return validationError;

        var repoAccessError = await EnsureRepositoryAccessAsync(effectiveHeartbeat.RepositoryName, cancellationToken);
        if (repoAccessError is not null)
            return repoAccessError;

        var utcNow = timeProvider.GetUtcNow().UtcDateTime;
        await developerRepository.UpsertAsync(
            effectiveHeartbeat.DeveloperEmail,
            effectiveHeartbeat.DeveloperName,
            azureUniqueName: null,
            utcNow,
            cancellationToken);

        var summary = await activeWorkStore.RecordHeartbeatAsync(effectiveHeartbeat, cancellationToken);
        await notificationPublisher.PublishActivityUpdatedAsync(summary, cancellationToken);

        return Ok(summary);
    }

    [HttpPost("tasks/claim")]
    public async Task<ActionResult<TaskClaimResponseDto>> ClaimTask(
        [FromBody] TaskClaimRequestDto request,
        CancellationToken cancellationToken)
    {
        var (authEmail, authName) = GetAuthenticatedIdentity();
        var effectiveRequest = string.IsNullOrWhiteSpace(authEmail)
            ? request
            : request with
            {
                DeveloperEmail = authEmail,
                DeveloperName = string.IsNullOrWhiteSpace(authName) ? request.DeveloperName : authName
            };

        var validationError = await ValidateRequestAsync(taskClaimValidator, effectiveRequest, cancellationToken);
        if (validationError is not null)
            return validationError;

        var repoAccessError = await EnsureRepositoryAccessAsync(effectiveRequest.RepositoryName, cancellationToken);
        if (repoAccessError is not null)
            return repoAccessError;

        var utcNow = timeProvider.GetUtcNow().UtcDateTime;
        var expiresAt = utcNow.AddHours(Math.Max(1, brainOptions.Value.DefaultTaskClaimHours));
        var normalizedFiles = (effectiveRequest.PlannedFiles ?? [])
            .Select(PathAndTextHelper.NormalizePath)
            .Where(f => !string.IsNullOrWhiteSpace(f))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        await developerRepository.UpsertAsync(
            effectiveRequest.DeveloperEmail,
            effectiveRequest.DeveloperName,
            azureUniqueName: null,
            utcNow,
            cancellationToken);

        await taskClaimRepository.DeactivateByDeveloperAndRepoAsync(
            effectiveRequest.DeveloperEmail,
            effectiveRequest.RepositoryName,
            cancellationToken);

        var entity = new TaskClaimEntity
        {
            Id = Guid.NewGuid(),
            DeveloperEmail = effectiveRequest.DeveloperEmail.Trim().ToLowerInvariant(),
            DeveloperName = string.IsNullOrWhiteSpace(effectiveRequest.DeveloperName)
                ? null
                : effectiveRequest.DeveloperName.Trim(),
            RepositoryName = effectiveRequest.RepositoryName.Trim(),
            ActiveBranch = string.IsNullOrWhiteSpace(effectiveRequest.ActiveBranch)
                ? "HEAD"
                : effectiveRequest.ActiveBranch.Trim(),
            Summary = effectiveRequest.Summary.Trim(),
            PlannedFilesJson = JsonSerializer.Serialize(normalizedFiles),
            IsActive = true,
            CreatedAtUtc = utcNow,
            ExpiresAtUtc = expiresAt
        };

        await taskClaimRepository.AddAsync(entity, cancellationToken);

        var response = new TaskClaimResponseDto(
            entity.Id,
            entity.DeveloperEmail,
            entity.DeveloperName,
            entity.RepositoryName,
            entity.ActiveBranch,
            entity.Summary,
            normalizedFiles,
            entity.CreatedAtUtc,
            entity.ExpiresAtUtc);

        await activeWorkStore.RecordTaskClaimAsync(response, cancellationToken);
        await notificationPublisher.PublishTaskClaimedAsync(response, cancellationToken);

        return Ok(response);
    }

    [HttpPost("overlap/check")]
    public async Task<ActionResult<OverlapCheckResponseDto>> CheckOverlap(
        [FromBody] OverlapCheckRequestDto request,
        CancellationToken cancellationToken)
    {
        var (authEmail, _) = GetAuthenticatedIdentity();
        var effectiveRequest = string.IsNullOrWhiteSpace(authEmail)
            ? request
            : request with { RequesterEmail = authEmail };

        var validationError = await ValidateRequestAsync(overlapValidator, effectiveRequest, cancellationToken);
        if (validationError is not null)
            return validationError;

        var repoAccessError = await EnsureRepositoryAccessAsync(effectiveRequest.RepositoryName, cancellationToken);
        if (repoAccessError is not null)
            return repoAccessError;

        var result = await overlapEngine.CheckOverlapAsync(effectiveRequest, cancellationToken);
        return Ok(result);
    }

    [HttpGet("activity")]
    public async Task<ActionResult<TeamActivityResponseDto>> GetTeamActivity(
        [FromQuery] string? repository,
        [FromQuery] string? branch,
        CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(repository))
        {
            var repoAccessError = await EnsureRepositoryAccessAsync(repository, cancellationToken);
            if (repoAccessError is not null)
                return repoAccessError;
        }

        var developers = await activeWorkStore.GetActiveWorkAsync(repository, branch, cancellationToken);

        if (string.IsNullOrWhiteSpace(repository) && TryGetUserScopedIdentity(out var userId, out var email))
        {
            var allowedRepos = await GetAllowedRepositoriesAsync(userId, email, cancellationToken);
            developers = developers
                .Where(d => allowedRepos.Contains(d.RepositoryName))
                .ToList();
        }

        return Ok(new TeamActivityResponseDto(repository, timeProvider.GetUtcNow().UtcDateTime, developers));
    }

    [HttpPost("context")]
    public async Task<ActionResult<ContextResponseDto>> GetContext(
        [FromBody] ContextRequestDto request,
        CancellationToken cancellationToken)
    {
        var validationError = await ValidateRequestAsync(contextValidator, request, cancellationToken);
        if (validationError is not null)
            return validationError;

        var repoAccessError = await EnsureRepositoryAccessAsync(request.RepositoryName, cancellationToken);
        if (repoAccessError is not null)
            return repoAccessError;

        var context = await contextService.GetContextAsync(request, cancellationToken);
        return Ok(context);
    }

    [HttpGet("plan")]
    public async Task<ActionResult<List<PlanItemDto>>> GetRepositoryPlan(
        [FromQuery] string repository,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(repository))
        {
            return ToProblemResult(new ServiceError(
                ApiErrorCodes.BadRequest,
                StatusCodes.Status400BadRequest,
                "repository query parameter is required."));
        }

        var repoAccessError = await EnsureRepositoryAccessAsync(repository, cancellationToken);
        if (repoAccessError is not null)
            return repoAccessError;

        var items = await planService.GetPlanByRepositoryAsync(repository, cancellationToken);
        return Ok(items);
    }

    [HttpPost("plan/sync")]
    public async Task<ActionResult<List<PlanItemDto>>> SyncRepositoryPlan(
        [FromQuery] string repository,
        [FromBody] ImportMarkdownPlanRequestDto request,
        CancellationToken cancellationToken)
    {
        var validationError = await ValidateRequestAsync(importPlanValidator, request, cancellationToken);
        if (validationError is not null)
            return validationError;

        var repoAccessError = await EnsureRepositoryAccessAsync(repository, cancellationToken);
        if (repoAccessError is not null)
            return repoAccessError;

        var project = await projectRepository.GetByRepositoryNameAsync(repository, cancellationToken);
        if (project is null)
        {
            return ToProblemResult(new ServiceError(
                ApiErrorCodes.ProjectNotFound,
                StatusCodes.Status404NotFound,
                "No project is linked to this repository. Create it in the dashboard first."));
        }

        _ = Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId);
        var (authEmail, _) = GetAuthenticatedIdentity();
        return ToActionResult(await planService.ImportFromMarkdownAsync(
            project.Id,
            userId,
            authEmail ?? string.Empty,
            User.IsInRole("Admin") || IsSharedApiKeyAuth(),
            request.Markdown,
            cancellationToken));
    }

    [HttpPatch("plan/{itemId:guid}")]
    public async Task<ActionResult<PlanItemDto>> UpdatePlanItemFromAgent(
        Guid itemId,
        [FromBody] UpdatePlanItemRequestDto request,
        CancellationToken cancellationToken)
    {
        var validationError = await ValidateRequestAsync(updatePlanItemValidator, request, cancellationToken);
        if (validationError is not null)
            return validationError;

        var (authEmail, authName) = GetAuthenticatedIdentity();
        var userId = Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var parsedId) && parsedId != Guid.Empty
            ? parsedId
            : (Guid?)null;
        var isAdmin = User.IsInRole("Admin") || IsSharedApiKeyAuth();

        var result = await planService.UpdateItemAsync(
            expectedProjectId: null,
            itemId,
            userId,
            authEmail,
            authName,
            isAdmin,
            request,
            cancellationToken);

        return ToActionResult(result);
    }

    [HttpPost("demo/seed")]
    [Authorize(Policy = "AdminOnly")]
    public async Task<IActionResult> SeedDemo(
        [FromQuery] string? repository,
        CancellationToken cancellationToken)
    {
        if (!environment.IsDevelopment())
            return NotFound();

        var repoName = string.IsNullOrWhiteSpace(repository) ? "MyScrumMasterApi" : repository.Trim();
        var utcNow = timeProvider.GetUtcNow().UtcDateTime;

        var demoDevelopers = new[]
        {
            (
                Email: "abdulhadi@company.com",
                Name: "Abdulhadi",
                Branch: "feature/auth",
                Files: new List<ActiveFileDto>
                {
                    new("Services/AuthService.cs", utcNow.AddMinutes(-1), true, "modified", 42, 8, ["LoginAsync", "RefreshTokenAsync"]),
                    new("Models/User.cs", utcNow.AddMinutes(-3), false, "modified", 12, 2, ["User"])
                },
                ClaimSummary: (string?)"JWT authentication and refresh token flow",
                PlannedFiles: new List<string> { "Controllers/AuthController.cs" }
            ),
            (
                Email: "mehmet@company.com",
                Name: "Mehmet",
                Branch: "feature/login-refactor",
                Files: new List<ActiveFileDto>
                {
                    new("Services/AuthService.cs", utcNow.AddMinutes(-2), false, "modified", 19, 11, ["ValidateCredentialsAsync"]),
                    new("Controllers/LoginController.cs", utcNow.AddMinutes(-4), false, "modified", 27, 4, ["PostLogin"])
                },
                ClaimSummary: (string?)null,
                PlannedFiles: new List<string>()
            ),
            (
                Email: "zeynep@company.com",
                Name: "Zeynep",
                Branch: "feature/payment-checkout",
                Files: new List<ActiveFileDto>
                {
                    new("Services/PaymentService.cs", utcNow.AddMinutes(-5), true, "added", 84, 0, ["CreateCheckoutSessionAsync", "VerifyWebhookSignature"])
                },
                ClaimSummary: (string?)"Payment and cart checkout integration",
                PlannedFiles: new List<string> { "Services/OrderService.cs" }
            )
        };

        foreach (var dev in demoDevelopers)
        {
            await developerRepository.UpsertAsync(dev.Email, dev.Name, null, utcNow, cancellationToken);
            var summary = await activeWorkStore.RecordHeartbeatAsync(
                new DeveloperHeartbeatDto(dev.Email, dev.Name, repoName, dev.Branch, dev.Files, utcNow),
                cancellationToken);

            if (!string.IsNullOrWhiteSpace(dev.ClaimSummary))
            {
                var claim = new TaskClaimResponseDto(
                    Guid.NewGuid(),
                    dev.Email,
                    dev.Name,
                    repoName,
                    dev.Branch,
                    dev.ClaimSummary,
                    dev.PlannedFiles,
                    utcNow,
                    utcNow.AddHours(8));
                summary = await activeWorkStore.RecordTaskClaimAsync(claim, cancellationToken);
            }

            await notificationPublisher.PublishActivityUpdatedAsync(summary, cancellationToken);
        }

        var demoEvents = new[]
        {
            new RepositoryActivityEventEntity
            {
                Id = Guid.NewGuid(),
                RepositoryName = repoName,
                EventType = DevOpsEventType.GitPush,
                ExternalId = "demo-push-101",
                ExternalUrl = "https://dev.azure.com/demo-org/MyScrumMaster/_git/MyScrumMasterApi/commit/demo101",
                AuthorEmail = "abdulhadi@company.com",
                AuthorName = "Abdulhadi",
                SourceBranch = "feature/auth",
                Title = "Push to feature/auth: Add JWT token signing & refresh rotation",
                Summary = "Added token rotation helpers and User refresh token columns.",
                ChangedFilesJson = JsonSerializer.Serialize(new[] { "Services/AuthService.cs", "Models/User.cs" }),
                OccurredAtUtc = utcNow.AddMinutes(-12),
                CreatedAtUtc = utcNow
            },
            new RepositoryActivityEventEntity
            {
                Id = Guid.NewGuid(),
                RepositoryName = repoName,
                EventType = DevOpsEventType.PullRequestCreated,
                ExternalId = "42",
                ExternalUrl = "https://dev.azure.com/demo-org/MyScrumMaster/_git/MyScrumMasterApi/pullrequest/42",
                AuthorEmail = "zeynep@company.com",
                AuthorName = "Zeynep",
                SourceBranch = "feature/payment-checkout",
                TargetBranch = "main",
                Title = "PR #42: Implement Payment Checkout Pipeline",
                Summary = "PR #42 (feature/payment-checkout -> main) [active]",
                ChangedFilesJson = JsonSerializer.Serialize(new[] { "Services/PaymentService.cs" }),
                OccurredAtUtc = utcNow.AddMinutes(-7),
                CreatedAtUtc = utcNow
            }
        };

        foreach (var ev in demoEvents)
        {
            await eventRepository.AddAsync(ev, cancellationToken);
            await notificationPublisher.PublishDevOpsEventAsync(
                new ContextItemDto(
                    ev.EventType.ToString(),
                    ev.Title,
                    ev.Summary,
                    ev.AuthorEmail,
                    ev.SourceBranch,
                    JsonSerializer.Deserialize<List<string>>(ev.ChangedFilesJson) ?? [],
                    ev.OccurredAtUtc,
                    ev.ExternalUrl),
                repoName,
                cancellationToken);
        }

        await planService.EnsureDefaultPlanItemsAsync(ProjectService.DefaultProjectId, repoName, cancellationToken);

        return Ok(new { seededDevelopers = demoDevelopers.Length, seededEvents = demoEvents.Length, repository = repoName });
    }

    private (string? Email, string? DisplayName) GetAuthenticatedIdentity()
    {
        if (User.Identity?.IsAuthenticated != true)
            return (null, null);

        var email = User.FindFirstValue(ClaimTypes.Email);
        var displayName = User.FindFirstValue(ClaimTypes.Name);
        return (email, displayName);
    }

    private bool IsSharedApiKeyAuth()
        => string.Equals(User.FindFirstValue("auth_method"), "shared_api_key", StringComparison.Ordinal);

    private bool TryGetUserScopedIdentity(out Guid userId, out string email)
    {
        userId = Guid.Empty;
        email = string.Empty;

        if (User.Identity?.IsAuthenticated != true || User.IsInRole("Admin") || IsSharedApiKeyAuth())
            return false;

        _ = Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out userId);
        email = User.FindFirstValue(ClaimTypes.Email) ?? string.Empty;
        return userId != Guid.Empty || !string.IsNullOrWhiteSpace(email);
    }

    private async Task<HashSet<string>> GetAllowedRepositoriesAsync(
        Guid userId,
        string email,
        CancellationToken cancellationToken)
    {
        var projects = await projectRepository.GetProjectsForDeveloperAsync(userId, email, cancellationToken);
        return projects
            .Select(p => p.Project.RepositoryName.Trim())
            .Where(r => !string.IsNullOrWhiteSpace(r))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    private async Task<ActionResult?> EnsureRepositoryAccessAsync(
        string repositoryName,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserScopedIdentity(out var userId, out var email))
            return null;

        var allowedRepos = await GetAllowedRepositoriesAsync(userId, email, cancellationToken);
        if (allowedRepos.Contains(repositoryName.Trim()))
            return null;

        return ToProblemResult(new ServiceError(
            ApiErrorCodes.ProjectAccessDenied,
            StatusCodes.Status403Forbidden,
            "You do not have access to this repository."));
    }
}
