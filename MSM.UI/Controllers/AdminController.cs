using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using MSM.BL.Abstract;
using MSM.COMMON.Dtos;
using MSM.UI.Hubs;

namespace MSM.UI.Controllers;

[ApiController]
[Route("api/admin")]
[Authorize(Policy = "AdminOnly")]
[EnableRateLimiting("msm-api")]
public class AdminController(
    IAdminService adminService,
    IValidator<UpdateUserRoleRequestDto> roleValidator,
    IValidator<CreateUserRequestDto> createUserValidator) : MsmControllerBase
{
    [HttpGet("overview")]
    [EndpointSummary("List all users and projects with platform totals")]
    public async Task<ActionResult<AdminOverviewDto>> GetOverview(CancellationToken cancellationToken)
    {
        var overview = await adminService.GetOverviewAsync(cancellationToken);
        return Ok(overview);
    }

    [HttpPatch("users/{id:guid}/role")]
    [EndpointSummary("Change a user's global role")]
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

    [HttpPost("users")]
    [EndpointSummary("Create a user with a one-time temporary password")]
    public async Task<ActionResult<CreatedUserDto>> CreateUser(
        [FromBody] CreateUserRequestDto request,
        CancellationToken cancellationToken)
    {
        var validationError = await ValidateRequestAsync(createUserValidator, request, cancellationToken);
        if (validationError is not null)
            return validationError;

        return ToActionResult(await adminService.CreateUserAsync(request, cancellationToken));
    }

    [HttpPatch("users/{id:guid}/status")]
    [EndpointSummary("Disable or enable a user")]
    public async Task<ActionResult<AdminUserSummaryDto>> UpdateUserStatus(
        Guid id,
        [FromBody] UpdateUserStatusRequestDto request,
        CancellationToken cancellationToken)
    {
        if (!TryGetAuthenticatedUserId(out var requesterId, out var errorResult))
            return errorResult!;

        var result = await adminService.SetUserDisabledAsync(id, request.Disabled, requesterId, cancellationToken);
        if (result.IsSuccess && request.Disabled)
            TeamHub.DisconnectUser(id);
        return ToActionResult(result);
    }

    [HttpDelete("users/{id:guid}")]
    [EndpointSummary("Delete a user permanently")]
    public async Task<IActionResult> DeleteUser(Guid id, CancellationToken cancellationToken)
    {
        if (!TryGetAuthenticatedUserId(out var requesterId, out var errorResult))
            return errorResult!;

        var result = await adminService.DeleteUserAsync(id, requesterId, cancellationToken);
        if (result.IsSuccess)
            TeamHub.DisconnectUser(id);
        return ToNoContentOrError(result);
    }
}
