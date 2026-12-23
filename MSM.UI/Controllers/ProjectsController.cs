using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using MSM.BL.Abstract;
using MSM.COMMON.Dtos;

namespace MSM.UI.Controllers;

[ApiController]
[Route("api/projects")]
[Authorize(Policy = "AuthenticatedUser")]
[EnableRateLimiting("brain-api")]
public class ProjectsController(
    IProjectService projectService,
    IAzureDevOpsSyncService devOpsSyncService,
    IValidator<CreateProjectRequestDto> createValidator,
    IValidator<AddProjectMemberRequestDto> addMemberValidator,
    IValidator<JoinProjectByCodeRequestDto> joinValidator,
    IValidator<AzureDevOpsConfigRequestDto> devOpsConfigValidator) : MsmControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<ProjectSummaryDto>>> GetMyProjects(CancellationToken cancellationToken)
    {
        if (!TryGetCurrentUser(out var id, out var email, out var displayName, out _, out var authError))
            return authError!;

        var projects = await projectService.GetMyProjectsAsync(id, email, displayName, cancellationToken);
        return Ok(projects);
    }

    [HttpPost]
    public async Task<ActionResult<ProjectDetailDto>> CreateProject(
        [FromBody] CreateProjectRequestDto request,
        CancellationToken cancellationToken)
    {
        var validationError = await ValidateRequestAsync(createValidator, request, cancellationToken);
        if (validationError is not null)
            return validationError;

        if (!TryGetCurrentUser(out var id, out var email, out var displayName, out _, out var authError))
            return authError!;

        return ToActionResult(await projectService.CreateProjectAsync(id, email, displayName, request, cancellationToken));
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ProjectDetailDto>> GetProjectDetail(
        Guid id,
        CancellationToken cancellationToken)
    {
        if (!TryGetCurrentUser(out var userId, out var email, out _, out var isAdmin, out var authError))
            return authError!;

        return ToActionResult(await projectService.GetProjectDetailAsync(id, userId, email, isAdmin, cancellationToken));
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> DeleteProject(
        Guid id,
        CancellationToken cancellationToken)
    {
        if (!TryGetCurrentUser(out var userId, out var email, out _, out var isAdmin, out var authError))
            return authError!;

        return ToNoContentOrError(await projectService.DeleteProjectAsync(id, userId, email, isAdmin, cancellationToken));
    }

    [HttpPost("{id:guid}/members")]
    public async Task<ActionResult<ProjectMemberDto>> AddMember(
        Guid id,
        [FromBody] AddProjectMemberRequestDto request,
        CancellationToken cancellationToken)
    {
        var validationError = await ValidateRequestAsync(addMemberValidator, request, cancellationToken);
        if (validationError is not null)
            return validationError;

        if (!TryGetCurrentUser(out var userId, out var email, out _, out var isAdmin, out var authError))
            return authError!;

        return ToActionResult(await projectService.AddMemberAsync(id, userId, email, isAdmin, request, cancellationToken));
    }

    [HttpDelete("{id:guid}/members/{memberId:guid}")]
    public async Task<IActionResult> RemoveMember(
        Guid id,
        Guid memberId,
        CancellationToken cancellationToken)
    {
        if (!TryGetCurrentUser(out var userId, out var email, out _, out var isAdmin, out var authError))
            return authError!;

        return ToNoContentOrError(await projectService.RemoveMemberAsync(id, memberId, userId, email, isAdmin, cancellationToken));
    }

    [HttpPost("{id:guid}/invite-code/regenerate")]
    public async Task<ActionResult<object>> RegenerateInviteCode(
        Guid id,
        CancellationToken cancellationToken)
    {
        if (!TryGetCurrentUser(out var userId, out var email, out _, out var isAdmin, out var authError))
            return authError!;

        var result = await projectService.RegenerateInviteCodeAsync(id, userId, email, isAdmin, cancellationToken);
        return result.IsSuccess ? Ok(new { inviteCode = result.Value }) : ToProblemResult(result.Error!);
    }

    [HttpPost("join")]
    public async Task<ActionResult<ProjectDetailDto>> JoinByInviteCode(
        [FromBody] JoinProjectByCodeRequestDto request,
        CancellationToken cancellationToken)
    {
        var validationError = await ValidateRequestAsync(joinValidator, request, cancellationToken);
        if (validationError is not null)
            return validationError;

        if (!TryGetCurrentUser(out var userId, out var email, out var displayName, out _, out var authError))
            return authError!;

        return ToActionResult(await projectService.JoinByInviteCodeAsync(
            userId,
            email,
            displayName,
            request.InviteCode,
            cancellationToken));
    }

    [HttpPut("{id:guid}/devops-config")]
    public async Task<ActionResult<AzureDevOpsConfigSummaryDto>> ConfigureAzureDevOps(
        Guid id,
        [FromBody] AzureDevOpsConfigRequestDto request,
        CancellationToken cancellationToken)
    {
        var validationError = await ValidateRequestAsync(devOpsConfigValidator, request, cancellationToken);
        if (validationError is not null)
            return validationError;

        if (!TryGetCurrentUser(out var userId, out var email, out _, out var isAdmin, out var authError))
            return authError!;

        return ToActionResult(await projectService.UpdateAzureDevOpsConfigAsync(
            id, userId, email, isAdmin, request, cancellationToken));
    }

    [HttpPost("{id:guid}/devops-sync")]
    public async Task<ActionResult<AzureDevOpsSyncResultDto>> SyncAzureDevOps(
        Guid id,
        CancellationToken cancellationToken)
    {
        if (!TryGetCurrentUser(out var userId, out var email, out _, out var isAdmin, out var authError))
            return authError!;

        return ToActionResult(await devOpsSyncService.SyncProjectAsync(id, userId, email, isAdmin, cancellationToken));
    }
}
