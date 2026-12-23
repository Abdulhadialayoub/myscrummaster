using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using MSM.BL.Abstract;
using MSM.COMMON.Dtos;

namespace MSM.UI.Controllers;

[ApiController]
[Route("api/admin")]
[Authorize(Policy = "AdminOnly")]
[EnableRateLimiting("brain-api")]
public class AdminController(
    IAdminService adminService,
    IValidator<UpdateUserRoleRequestDto> roleValidator) : MsmControllerBase
{
    [HttpGet("overview")]
    public async Task<ActionResult<AdminOverviewDto>> GetOverview(CancellationToken cancellationToken)
    {
        var overview = await adminService.GetOverviewAsync(cancellationToken);
        return Ok(overview);
    }

    [HttpPatch("users/{id:guid}/role")]
    public async Task<ActionResult<AdminUserSummaryDto>> UpdateUserRole(
        Guid id,
        [FromBody] UpdateUserRoleRequestDto request,
        CancellationToken cancellationToken)
    {
        var validationError = await ValidateRequestAsync(roleValidator, request, cancellationToken);
        if (validationError is not null)
            return validationError;

        return ToActionResult(await adminService.UpdateUserRoleAsync(id, request.Role, cancellationToken));
    }
}
