using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using MSM.BL.Abstract;
using MSM.COMMON.Dtos;

namespace MSM.UI.Controllers;

[ApiController]
[Route("api/projects/{projectId:guid}/diagrams")]
[Authorize(Policy = "AuthenticatedUser")]
[EnableRateLimiting("msm-api")]
public class DiagramsController(
    IProjectDiagramService diagramService,
    IValidator<SaveDiagramRequestDto> saveValidator) : MsmControllerBase
{
    [HttpGet]
    [EndpointSummary("List the use case, sequence, and other diagrams of a project")]
    public async Task<ActionResult<List<ProjectDiagramDto>>> GetDiagrams(Guid projectId, CancellationToken cancellationToken)
    {
        if (!TryGetCurrentUser(out var userId, out var email, out _, out var isAdmin, out var authError))
            return authError!;

        return ToActionResult(await diagramService.GetAsync(projectId, userId, email, isAdmin, cancellationToken));
    }

    [HttpPost]
    [EndpointSummary("Add a diagram, or replace the one with the same title")]
    public async Task<ActionResult<ProjectDiagramDto>> SaveDiagram(
        Guid projectId,
        [FromBody] SaveDiagramRequestDto request,
        CancellationToken cancellationToken)
    {
        var validationError = await ValidateRequestAsync(saveValidator, request, cancellationToken);
        if (validationError is not null)
            return validationError;

        if (!TryGetCurrentUser(out var userId, out var email, out _, out var isAdmin, out var authError))
            return authError!;

        return ToActionResult(await diagramService.SaveAsync(projectId, userId, email, isAdmin, request, cancellationToken));
    }

    [HttpDelete("{diagramId:guid}")]
    [EndpointSummary("Delete a diagram")]
    public async Task<IActionResult> DeleteDiagram(Guid projectId, Guid diagramId, CancellationToken cancellationToken)
    {
        if (!TryGetCurrentUser(out var userId, out var email, out _, out var isAdmin, out var authError))
            return authError!;

        return ToNoContentOrError(await diagramService.DeleteAsync(projectId, diagramId, userId, email, isAdmin, cancellationToken));
    }
}
