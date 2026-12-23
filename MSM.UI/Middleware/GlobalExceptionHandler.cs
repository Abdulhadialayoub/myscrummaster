using System.Net.Sockets;
using FluentValidation;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MSM.COMMON.Errors;
using Npgsql;

namespace MSM.UI.Middleware;

public class GlobalExceptionHandler(
    IHostEnvironment environment,
    ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        var correlationId = httpContext.TraceIdentifier;

        if (exception is ValidationException validationEx)
        {
            var errors = validationEx.Errors
                .GroupBy(e => e.PropertyName)
                .ToDictionary(
                    g => g.Key,
                    g => g.Select(e => e.ErrorMessage).ToArray());

            var validationProblem = new HttpValidationProblemDetails(errors)
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Validation failed",
                Detail = "One or more validation errors occurred.",
                Instance = httpContext.Request.Path
            };
            validationProblem.Extensions["errorCode"] = ApiErrorCodes.ValidationError;
            validationProblem.Extensions["correlationId"] = correlationId;

            httpContext.Response.StatusCode = StatusCodes.Status400BadRequest;
            await httpContext.Response.WriteAsJsonAsync(validationProblem, cancellationToken);
            return true;
        }

        var (statusCode, title, errorCode) = MapException(exception);

        if (statusCode >= 500)
        {
            logger.LogError(exception,
                "Unhandled exception {ErrorCode} (CorrelationId: {CorrelationId})",
                errorCode, correlationId);
        }
        else
        {
            logger.LogWarning(
                "Request error {StatusCode} {ErrorCode} (CorrelationId: {CorrelationId}): {Message}",
                statusCode, errorCode, correlationId, exception.Message);
        }

        var detail = statusCode < 500 || environment.IsDevelopment()
            ? exception.Message
            : errorCode == ApiErrorCodes.DatabaseUnavailable
                ? "Database service is currently unavailable."
                : "An unexpected error occurred.";

        var problem = new ProblemDetails
        {
            Status = statusCode,
            Title = title,
            Detail = detail,
            Instance = httpContext.Request.Path
        };
        problem.Extensions["errorCode"] = errorCode;
        problem.Extensions["correlationId"] = correlationId;

        httpContext.Response.StatusCode = statusCode;
        await httpContext.Response.WriteAsJsonAsync(problem, cancellationToken);
        return true;
    }

    private static (int StatusCode, string Title, string ErrorCode) MapException(Exception exception)
    {
        if (exception is MsmException msmEx)
            return (msmEx.StatusCode, GetDefaultTitle(msmEx.StatusCode), msmEx.ErrorCode);

        var pgConstraint = TryMapPostgresConstraint(exception);
        if (pgConstraint is not null)
            return pgConstraint.Value;

        if (ContainsDatabaseFailure(exception))
            return (StatusCodes.Status503ServiceUnavailable, "Service Unavailable", ApiErrorCodes.DatabaseUnavailable);

        return exception switch
        {
            UnauthorizedAccessException ex => MapUnauthorized(ex),
            KeyNotFoundException ex => MapNotFound(ex),
            InvalidOperationException ex => MapInvalidOperation(ex),
            ArgumentException => (StatusCodes.Status400BadRequest, "Bad request", ApiErrorCodes.BadRequest),
            TimeoutException => (StatusCodes.Status504GatewayTimeout, "Gateway Timeout", ApiErrorCodes.UpstreamTimeout),
            _ => (StatusCodes.Status500InternalServerError, "Internal server error", ApiErrorCodes.InternalServerError)
        };
    }

    private static (int StatusCode, string Title, string ErrorCode) MapUnauthorized(UnauthorizedAccessException ex)
    {
        if (ex.Message.Contains("Invalid email or password", StringComparison.OrdinalIgnoreCase))
            return (StatusCodes.Status401Unauthorized, "Unauthorized", ApiErrorCodes.AuthInvalidCredentials);

        if (ex.Message.Contains("not a member", StringComparison.OrdinalIgnoreCase)
            || ex.Message.Contains("Only project owners", StringComparison.OrdinalIgnoreCase)
            || ex.Message.Contains("Admin", StringComparison.OrdinalIgnoreCase))
        {
            return (StatusCodes.Status403Forbidden, "Forbidden", ApiErrorCodes.ProjectAccessDenied);
        }

        return (StatusCodes.Status401Unauthorized, "Unauthorized", ApiErrorCodes.AuthUnauthorized);
    }

    private static (int StatusCode, string Title, string ErrorCode) MapNotFound(KeyNotFoundException ex)
    {
        if (ex.Message.Contains("invite code", StringComparison.OrdinalIgnoreCase))
            return (StatusCodes.Status404NotFound, "Not Found", ApiErrorCodes.ProjectInvalidInviteCode);

        if (ex.Message.Contains("Plan item", StringComparison.OrdinalIgnoreCase))
            return (StatusCodes.Status404NotFound, "Not Found", ApiErrorCodes.PlanItemNotFound);

        if (ex.Message.Contains("Project", StringComparison.OrdinalIgnoreCase))
            return (StatusCodes.Status404NotFound, "Not Found", ApiErrorCodes.ProjectNotFound);

        return (StatusCodes.Status404NotFound, "Resource not found", ApiErrorCodes.NotFound);
    }

    private static (int StatusCode, string Title, string ErrorCode) MapInvalidOperation(InvalidOperationException ex)
    {
        if (ex.Message.Contains("already registered", StringComparison.OrdinalIgnoreCase))
            return (StatusCodes.Status409Conflict, "Conflict", ApiErrorCodes.AuthEmailAlreadyExists);

        if (ex.Message.Contains("owner", StringComparison.OrdinalIgnoreCase))
            return (StatusCodes.Status409Conflict, "Conflict", ApiErrorCodes.ProjectOwnerCannotBeRemoved);

        if (ex.Message.Contains("Azure DevOps", StringComparison.OrdinalIgnoreCase))
            return (StatusCodes.Status400BadRequest, "Bad Request", ApiErrorCodes.DevOpsNotConfigured);

        return (StatusCodes.Status409Conflict, "Conflict", ApiErrorCodes.Conflict);
    }

    private static (int StatusCode, string Title, string ErrorCode)? TryMapPostgresConstraint(Exception exception)
    {
        for (Exception? current = exception; current is not null; current = current.InnerException)
        {
            if (current is PostgresException pg)
            {
                return pg.SqlState switch
                {
                    "23505" => (StatusCodes.Status409Conflict, "Conflict", ApiErrorCodes.Conflict),
                    "22001" or "23503" or "23502" => (StatusCodes.Status400BadRequest, "Bad Request", ApiErrorCodes.BadRequest),
                    _ => null
                };
            }
        }
        return null;
    }

    private static bool ContainsDatabaseFailure(Exception exception)
    {
        for (Exception? current = exception; current is not null; current = current.InnerException)
        {
            if (current is NpgsqlException or DbUpdateException or SocketException)
                return true;
        }
        return false;
    }

    private static string GetDefaultTitle(int statusCode) => statusCode switch
    {
        StatusCodes.Status400BadRequest => "Bad Request",
        StatusCodes.Status401Unauthorized => "Unauthorized",
        StatusCodes.Status403Forbidden => "Forbidden",
        StatusCodes.Status404NotFound => "Not Found",
        StatusCodes.Status409Conflict => "Conflict",
        StatusCodes.Status429TooManyRequests => "Too Many Requests",
        StatusCodes.Status503ServiceUnavailable => "Service Unavailable",
        StatusCodes.Status504GatewayTimeout => "Gateway Timeout",
        _ => "Internal Server Error"
    };
}
