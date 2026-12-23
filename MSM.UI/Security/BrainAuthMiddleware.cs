using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using MSM.BL.Options;
using MSM.COMMON.Errors;

namespace MSM.UI.Security;

public class BrainAuthMiddleware(RequestDelegate next)
{
    public const string WebhookSecretHeaderName = "X-MSM-Webhook-Secret";

    public async Task InvokeAsync(
        HttpContext context,
        IOptions<BrainOptions> options,
        IHostEnvironment environment)
    {
        var path = context.Request.Path.Value ?? string.Empty;
        var brainOptions = options.Value;

        if (path.StartsWith("/api/webhooks/azure-devops", StringComparison.OrdinalIgnoreCase))
        {
            if (string.IsNullOrWhiteSpace(brainOptions.WebhookSecret))
            {
                if (environment.IsProduction())
                {
                    await WriteProblemAsync(
                        context,
                        StatusCodes.Status503ServiceUnavailable,
                        "Service Unavailable",
                        "Webhook authentication is not configured.",
                        ApiErrorCodes.InternalServerError);
                    return;
                }
            }
            else
            {
                var headerAuthorized = context.Request.Headers.TryGetValue(WebhookSecretHeaderName, out var providedSecret)
                    && ConstantTimeEquals(providedSecret.ToString(), brainOptions.WebhookSecret);

                var basicAuthorized = TryValidateBasicAuthPassword(
                    context.Request.Headers.Authorization.ToString(),
                    brainOptions.WebhookSecret);

                if (!headerAuthorized && !basicAuthorized)
                {
                    await WriteProblemAsync(
                        context,
                        StatusCodes.Status401Unauthorized,
                        "Unauthorized",
                        "Invalid or missing webhook credentials.",
                        ApiErrorCodes.AuthUnauthorized);
                    return;
                }
            }
        }

        await next(context);
    }

    private static async Task WriteProblemAsync(
        HttpContext context,
        int statusCode,
        string title,
        string detail,
        string errorCode)
    {
        var problem = new ProblemDetails
        {
            Status = statusCode,
            Title = title,
            Detail = detail,
            Instance = context.Request.Path
        };
        problem.Extensions["errorCode"] = errorCode;
        problem.Extensions["correlationId"] = context.TraceIdentifier;

        context.Response.StatusCode = statusCode;
        await context.Response.WriteAsJsonAsync(problem);
    }

    private static bool TryValidateBasicAuthPassword(string? authorizationHeader, string expectedSecret)
    {
        if (string.IsNullOrWhiteSpace(authorizationHeader)
            || !authorizationHeader.StartsWith("Basic ", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        try
        {
            var encoded = authorizationHeader["Basic ".Length..].Trim();
            var decoded = Encoding.UTF8.GetString(Convert.FromBase64String(encoded));
            var colonIndex = decoded.IndexOf(':');
            if (colonIndex < 0)
                return false;

            var password = decoded[(colonIndex + 1)..];
            return ConstantTimeEquals(password, expectedSecret);
        }
        catch
        {
            return false;
        }
    }

    private static bool ConstantTimeEquals(string left, string right)
    {
        var leftBytes = Encoding.UTF8.GetBytes(left);
        var rightBytes = Encoding.UTF8.GetBytes(right);
        return leftBytes.Length == rightBytes.Length
               && CryptographicOperations.FixedTimeEquals(leftBytes, rightBytes);
    }
}
