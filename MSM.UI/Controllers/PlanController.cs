using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using MSM.BL.Abstract;
using MSM.COMMON.Dtos;

namespace MSM.UI.Controllers;

[ApiController]
[Route("api/projects/{projectId:guid}/plan")]
[Authorize(Policy = "AuthenticatedUser")]
[EnableRateLimiting("msm-api")]
public class PlanController(
    IProjectPlanService planService,
    IValidator<CreatePlanItemRequestDto> createValidator,
    IValidator<ImportMarkdownPlanRequestDto> importValidator,
    IValidator<UpdatePlanItemRequestDto> updateValidator) : MsmControllerBase
{
    [HttpGet]
    [EndpointSummary("List the tasks of a project")]
    public async Task<ActionResult<List<PlanItemDto>>> GetPlan(
        Guid projectId,
        CancellationToken cancellationToken)
    {
        if (!TryGetCurrentUser(out var userId, out var email, out _, out var isAdmin, out var authError))
            return authError!;

        return ToActionResult(await planService.GetPlanByProjectAsync(projectId, userId, email, isAdmin, cancellationToken));
    }

    [HttpPost]
    [EndpointSummary("Add a task")]
    public async Task<ActionResult<PlanItemDto>> CreateItem(
        Guid projectId,
        [FromBody] CreatePlanItemRequestDto request,
        CancellationToken cancellationToken)
    {
        var validationError = await ValidateRequestAsync(createValidator, request, cancellationToken);
        if (validationError is not null)
            return validationError;

        if (!TryGetCurrentUser(out var userId, out var email, out _, out var isAdmin, out var authError))
            return authError!;

        return ToActionResult(await planService.CreateItemAsync(projectId, userId, email, isAdmin, request, cancellationToken));
    }

    [HttpPost("import-markdown")]
    [EndpointSummary("Import tasks from a Markdown plan")]
    public async Task<ActionResult<List<PlanItemDto>>> ImportMarkdown(
        Guid projectId,
        [FromBody] ImportMarkdownPlanRequestDto request,
        CancellationToken cancellationToken)
    {
        var validationError = await ValidateRequestAsync(importValidator, request, cancellationToken);
        if (validationError is not null)
            return validationError;

        if (!TryGetCurrentUser(out var userId, out var email, out _, out var isAdmin, out var authError))
            return authError!;

        return ToActionResult(await planService.ImportFromMarkdownAsync(
            projectId, userId, email, isAdmin, request.Markdown, cancellationToken));
    }

    [HttpPatch("{itemId:guid}")]
    [EndpointSummary("Update a task")]
    public async Task<ActionResult<PlanItemDto>> UpdateItem(
        Guid projectId,
        Guid itemId,
        [FromBody] UpdatePlanItemRequestDto request,
        CancellationToken cancellationToken)
    {
        var validationError = await ValidateRequestAsync(updateValidator, request, cancellationToken);
        if (validationError is not null)
            return validationError;

        if (!TryGetCurrentUser(out var userId, out var email, out var displayName, out var isAdmin, out var authError))
            return authError!;

        return ToActionResult(await planService.UpdateItemAsync(
            projectId,
            itemId,
            userId,
            email,
            displayName,
            isAdmin,
            request,
            cancellationToken));
    }

    [HttpDelete("{itemId:guid}")]
    [EndpointSummary("Delete a task")]
    public async Task<IActionResult> DeleteItem(
        Guid projectId,
        Guid itemId,
        CancellationToken cancellationToken)
    {
        if (!TryGetCurrentUser(out var userId, out var email, out _, out var isAdmin, out var authError))
            return authError!;

        return ToNoContentOrError(await planService.DeleteItemAsync(projectId, itemId, userId, email, isAdmin, cancellationToken));
    }
}
