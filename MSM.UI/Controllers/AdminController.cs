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
    IActivityRetentionService retentionService,
    IValidator<UpdateUserRoleRequestDto> roleValidator,
    IValidator<CreateUserRequestDto> createUserValidator,
    IValidator<ActivityRetentionDto> retentionValidator) : MsmControllerBase
{
    [HttpGet("overview")]
    [EndpointSummary("List all users and projects with platform totals")]
    public async Task<ActionResult<AdminOverviewDto>> GetOverview(CancellationToken cancellationToken)
    {
        var overview = await adminService.GetOverviewAsync(cancellationToken);
        return Ok(overview);
    }

    [HttpGet("activity-retention")]
    [EndpointSummary("Get how many hours old activity is kept")]
    public async Task<ActionResult<ActivityRetentionDto>> GetActivityRetention(CancellationToken cancellationToken)
        => Ok(await retentionService.GetAsync(cancellationToken));

    [HttpPut("activity-retention")]
    [EndpointSummary("Set how many hours old activity is kept (0 = forever)")]
    public async Task<ActionResult<ActivityRetentionDto>> UpdateActivityRetention(
        [FromBody] ActivityRetentionDto request,
        CancellationToken cancellationToken)
    {
        var validationError = await ValidateRequestAsync(retentionValidator, request, cancellationToken);
        if (validationError is not null)
            return validationError;

        return Ok(await retentionService.UpdateAsync(request.Hours, cancellationToken));
    }

    [HttpPost("activity-cleanup")]
    [EndpointSummary("Delete old activity now instead of at the next hourly run")]
    public async Task<ActionResult<ActivityCleanupResultDto>> DeleteOldActivity(CancellationToken cancellationToken)
        => Ok(new ActivityCleanupResultDto(await retentionService.DeleteOldActivityAsync(cancellationToken)));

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
