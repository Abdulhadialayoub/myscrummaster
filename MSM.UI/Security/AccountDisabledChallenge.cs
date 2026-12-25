using MSM.BL.Concrete;
using MSM.COMMON.Errors;

namespace MSM.UI.Security;

/// <summary>Tells a disabled account why its session or token stopped working. Every other refused token gets the usual empty 401.</summary>
public static class AccountDisabledChallenge
{
    /// <returns>False when the request was refused for another reason.</returns>
    public static async Task<bool> TryWriteAsync(HttpContext context, Exception? failure)
    {
        if (failure?.Message != AuthService.AccountDisabledMessage)
            return false;

        await WebhookAuthMiddleware.WriteProblemAsync(
            context, StatusCodes.Status401Unauthorized, "Unauthorized", AuthService.AccountDisabledMessage, ApiErrorCodes.AuthAccountDisabled);
        return true;
    }
}
