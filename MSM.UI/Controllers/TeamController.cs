using System.Security.Claims;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using MSM.BL.Abstract;
using MSM.COMMON.Dtos;
using MSM.COMMON.Errors;
using MSM.COMMON.Results;
using MSM.DAL.Abstract;

namespace MSM.UI.Controllers;

[ApiController]
[Route("api/team")]
[Authorize(Policy = "MsmAccess")]
[EnableRateLimiting("msm-api")]
public class TeamController(
    IActiveWorkStore activeWorkStore,
    IOverlapEngine overlapEngine,
    IContextService contextService,
    IProjectPlanService planService,
    IProjectRepository projectRepository,
    IDeveloperRepository developerRepository,
    ITaskClaimService taskClaimService,
    ITeamNotificationPublisher notificationPublisher,
    TimeProvider timeProvider,
    IValidator<DeveloperHeartbeatDto> heartbeatValidator,
    IValidator<TaskClaimRequestDto> taskClaimValidator,
    IValidator<OverlapCheckRequestDto> overlapValidator,
    IValidator<ContextRequestDto> contextValidator,
    IValidator<UpdatePlanItemRequestDto> updatePlanItemValidator,
    IValidator<ImportMarkdownPlanRequestDto> importPlanValidator) : MsmControllerBase
{
    [HttpPost("heartbeat")]
    [EndpointSummary("Report the files you are working on")]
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
    [EndpointSummary("Announce a task and its planned files")]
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

        return Ok(await taskClaimService.ClaimAsync(effectiveRequest, cancellationToken));
    }

    [HttpPost("overlap/check")]
    [EndpointSummary("Check planned work for conflicts with teammates")]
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
    [EndpointSummary("See who is working on what")]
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
    [EndpointSummary("Get recent team activity related to a question")]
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
    [EndpointSummary("List the tasks of a repository")]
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
    [EndpointSummary("Sync a Markdown plan without duplicates")]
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
    [EndpointSummary("Update a task by repository")]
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
