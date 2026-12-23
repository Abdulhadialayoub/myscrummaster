using System.Security.Claims;
using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using MSM.COMMON.Errors;
using MSM.COMMON.Results;

namespace MSM.UI.Controllers;

public abstract class MsmControllerBase : ControllerBase
{
    protected async Task<ActionResult?> ValidateRequestAsync<T>(
        IValidator<T> validator,
        T request,
        CancellationToken cancellationToken)
    {
        var validationResult = await validator.ValidateAsync(request, cancellationToken);
        if (validationResult.IsValid)
            return null;

        var errors = validationResult.Errors
            .GroupBy(e => e.PropertyName)
            .ToDictionary(
                g => g.Key,
                g => g.Select(e => e.ErrorMessage).ToArray());

        var problem = new HttpValidationProblemDetails(errors)
        {
            Status = StatusCodes.Status400BadRequest,
            Title = "Validation failed",
            Detail = "One or more validation errors occurred.",
            Instance = Request?.Path.Value
        };
        problem.Extensions["errorCode"] = ApiErrorCodes.ValidationError;
        if (HttpContext is not null)
            problem.Extensions["correlationId"] = HttpContext.TraceIdentifier;

        return BadRequest(problem);
    }

    protected ActionResult ToProblemResult(ServiceError error)
    {
        var problem = new ProblemDetails
        {
            Status = error.StatusCode,
            Title = GetDefaultTitle(error.StatusCode),
            Detail = error.Message,
            Instance = Request?.Path.Value
        };
        problem.Extensions["errorCode"] = error.ErrorCode;
        if (HttpContext is not null)
            problem.Extensions["correlationId"] = HttpContext.TraceIdentifier;

        return new ObjectResult(problem) { StatusCode = error.StatusCode };
    }

    protected ActionResult<T> ToActionResult<T>(ServiceResult<T> result)
        => result.IsSuccess ? Ok(result.Value) : ToProblemResult(result.Error!);

    protected IActionResult ToNoContentOrError(ServiceResult result)
        => result.IsSuccess ? NoContent() : ToProblemResult(result.Error!);

    protected bool TryGetAuthenticatedUserId(out Guid userId, out ActionResult? errorResult)
    {
        var rawId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(rawId, out userId) || userId == Guid.Empty)
        {
            errorResult = ToProblemResult(new ServiceError(
                ApiErrorCodes.AuthUnauthorized,
                StatusCodes.Status401Unauthorized,
                "Token does not represent an individual developer account."));
            return false;
        }

        errorResult = null;
        return true;
    }

    protected bool TryGetCurrentUser(
        out Guid userId,
        out string email,
        out string? displayName,
        out bool isAdmin,
        out ActionResult? errorResult)
    {
        if (!TryGetAuthenticatedUserId(out userId, out errorResult))
        {
            email = string.Empty;
            displayName = null;
            isAdmin = false;
            return false;
        }

        var emailClaim = User.FindFirstValue(ClaimTypes.Email);
        if (string.IsNullOrWhiteSpace(emailClaim))
        {
            email = string.Empty;
            displayName = null;
            isAdmin = false;
            errorResult = ToProblemResult(new ServiceError(
                ApiErrorCodes.AuthUnauthorized,
                StatusCodes.Status401Unauthorized,
                "Missing email claim."));
            return false;
        }

        email = emailClaim;
        displayName = User.FindFirstValue(ClaimTypes.Name);
        isAdmin = User.IsInRole("Admin");
        errorResult = null;
        return true;
    }

    private static string GetDefaultTitle(int statusCode) => statusCode switch
    {
        StatusCodes.Status400BadRequest => "Bad Request",
        StatusCodes.Status401Unauthorized => "Unauthorized",
        StatusCodes.Status403Forbidden => "Forbidden",
        StatusCodes.Status404NotFound => "Not Found",
        StatusCodes.Status409Conflict => "Conflict",
        StatusCodes.Status429TooManyRequests => "Too Many Requests",
        StatusCodes.Status502BadGateway => "Bad Gateway",
        StatusCodes.Status503ServiceUnavailable => "Service Unavailable",
        _ => "Internal Server Error"
    };
}
