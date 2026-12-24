using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using MSM.BL.Abstract;
using MSM.COMMON.Dtos;

namespace MSM.UI.Controllers;

[ApiController]
[Route("api/projects/{projectId:guid}/messages")]
[Authorize(Policy = "AuthenticatedUser")]
[EnableRateLimiting("msm-api")]
public class MessagesController(
    IProjectMessageService messageService,
    IValidator<PostMessageRequestDto> postValidator) : MsmControllerBase
{
    [HttpGet]
    [EndpointSummary("Read the team chat, or the notes of one task")]
    public async Task<ActionResult<List<ProjectMessageDto>>> GetMessages(
        Guid projectId,
        [FromQuery] Guid? planItemId,
        CancellationToken cancellationToken)
    {
        if (!TryGetCurrentUser(out var userId, out var email, out _, out _, out var authError))
            return authError!;

        return ToActionResult(await messageService.GetAsync(projectId, planItemId, userId, email, cancellationToken));
    }

    [HttpPost]
    [EndpointSummary("Write to the team chat or add a note to a task")]
    public async Task<ActionResult<ProjectMessageDto>> PostMessage(
        Guid projectId,
        [FromBody] PostMessageRequestDto request,
        CancellationToken cancellationToken)
    {
        var validationError = await ValidateRequestAsync(postValidator, request, cancellationToken);
        if (validationError is not null)
            return validationError;

        if (!TryGetCurrentUser(out var userId, out var email, out var displayName, out _, out var authError))
            return authError!;

        return ToActionResult(await messageService.PostAsync(projectId, userId, email, displayName, request, cancellationToken));
    }
}
