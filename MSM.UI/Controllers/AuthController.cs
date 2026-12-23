using System.Security.Claims;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using MSM.BL.Abstract;
using MSM.COMMON.Dtos;
using MSM.COMMON.Errors;
using MSM.COMMON.Results;

namespace MSM.UI.Controllers;

[ApiController]
[Route("api/auth")]
[EnableRateLimiting("msm-api")]
public class AuthController(
    IAuthService authService,
    IValidator<RegisterRequestDto> registerValidator,
    IValidator<LoginRequestDto> loginValidator,
    IValidator<CreatePatRequestDto> createPatValidator,
    IValidator<ApproveDeviceRequestDto> approveDeviceValidator,
    IValidator<ConnectDeviceRequestDto> connectDeviceValidator,
    IValidator<VerifyTwoFactorLoginRequestDto> verifyTwoFactorValidator,
    IValidator<EnableTwoFactorRequestDto> enableTwoFactorValidator,
    IValidator<DisableTwoFactorRequestDto> disableTwoFactorValidator,
    IValidator<RegenerateRecoveryCodesRequestDto> regenerateRecoveryCodesValidator,
    IValidator<ForgotPasswordRequestDto> forgotPasswordValidator,
    IValidator<ResetPasswordRequestDto> resetPasswordValidator,
    IValidator<ChangePasswordRequestDto> changePasswordValidator,
    IValidator<UpdateProfileRequestDto> updateProfileValidator) : MsmControllerBase
{
    [HttpPost("register")]
    [EndpointSummary("Create an account and sign in")]
    [AllowAnonymous]
    [EnableRateLimiting("auth-strict")]
    public async Task<ActionResult<AuthResponseDto>> Register(
        [FromBody] RegisterRequestDto request,
        CancellationToken cancellationToken)
    {
        var validationError = await ValidateRequestAsync(registerValidator, request, cancellationToken);
        if (validationError is not null)
            return validationError;

        return ToActionResult(await authService.RegisterAsync(request, cancellationToken));
    }

    [HttpPost("login")]
    [EndpointSummary("Sign in and get an access token")]
    [AllowAnonymous]
    [EnableRateLimiting("auth-strict")]
    public async Task<ActionResult<AuthResponseDto>> Login(
        [FromBody] LoginRequestDto request,
        CancellationToken cancellationToken)
    {
        var validationError = await ValidateRequestAsync(loginValidator, request, cancellationToken);
        if (validationError is not null)
            return validationError;

        return ToActionResult(await authService.LoginAsync(request, cancellationToken));
    }

    [HttpPost("2fa/verify-login")]
    [EndpointSummary("Finish signing in with a 2FA code")]
    [AllowAnonymous]
    [EnableRateLimiting("auth-strict")]
    public async Task<ActionResult<AuthResponseDto>> VerifyTwoFactorLogin(
        [FromBody] VerifyTwoFactorLoginRequestDto request,
        CancellationToken cancellationToken)
    {
        var validationError = await ValidateRequestAsync(verifyTwoFactorValidator, request, cancellationToken);
        if (validationError is not null)
            return validationError;

        return ToActionResult(await authService.VerifyTwoFactorLoginAsync(request, cancellationToken));
    }

    [HttpPost("forgot-password")]
    [EndpointSummary("Email a password reset code")]
    [AllowAnonymous]
    [EnableRateLimiting("auth-strict")]
    public async Task<ActionResult<ForgotPasswordResponseDto>> ForgotPassword(
        [FromBody] ForgotPasswordRequestDto request,
        CancellationToken cancellationToken)
    {
        var validationError = await ValidateRequestAsync(forgotPasswordValidator, request, cancellationToken);
        if (validationError is not null)
            return validationError;

        return ToActionResult(await authService.RequestPasswordResetAsync(request, cancellationToken));
    }

    [HttpPost("reset-password")]
    [EndpointSummary("Set a new password with a reset code")]
    [AllowAnonymous]
    [EnableRateLimiting("auth-strict")]
    public async Task<IActionResult> ResetPassword(
        [FromBody] ResetPasswordRequestDto request,
        CancellationToken cancellationToken)
    {
        var validationError = await ValidateRequestAsync(resetPasswordValidator, request, cancellationToken);
        if (validationError is not null)
            return validationError;

        return ToNoContentOrError(await authService.ResetPasswordAsync(request, cancellationToken));
    }

    [HttpPost("change-password")]
    [EndpointSummary("Change your password")]
    [Authorize(Policy = "AuthenticatedUser")]
    [EnableRateLimiting("auth-strict")]
    public async Task<IActionResult> ChangePassword(
        [FromBody] ChangePasswordRequestDto request,
        CancellationToken cancellationToken)
    {
        var validationError = await ValidateRequestAsync(changePasswordValidator, request, cancellationToken);
        if (validationError is not null)
            return validationError;

        if (!TryGetAuthenticatedUserId(out var userId, out var authError))
            return authError!;

        var email = User.FindFirstValue(ClaimTypes.Email);
        return ToNoContentOrError(await authService.ChangePasswordAsync(userId, request, email, cancellationToken));
    }

    [HttpGet("2fa/status")]
    [EndpointSummary("Check whether 2FA is on")]
    [Authorize(Policy = "AuthenticatedUser")]
    public async Task<ActionResult<TwoFactorStatusDto>> GetTwoFactorStatus(CancellationToken cancellationToken)
    {
        if (!TryGetAuthenticatedUserId(out var userId, out var authError))
            return authError!;

        var email = User.FindFirstValue(ClaimTypes.Email);
        return ToActionResult(await authService.GetTwoFactorStatusAsync(userId, email, cancellationToken));
    }

    [HttpPost("2fa/setup")]
    [EndpointSummary("Start 2FA setup and get the secret")]
    [Authorize(Policy = "AuthenticatedUser")]
    public async Task<ActionResult<TwoFactorSetupResponseDto>> SetupTwoFactor(CancellationToken cancellationToken)
    {
        if (!TryGetAuthenticatedUserId(out var userId, out var authError))
            return authError!;

        var email = User.FindFirstValue(ClaimTypes.Email);
        return ToActionResult(await authService.BeginTwoFactorSetupAsync(userId, email, cancellationToken));
    }

    [HttpPost("2fa/enable")]
    [EndpointSummary("Turn on 2FA and get recovery codes")]
    [Authorize(Policy = "AuthenticatedUser")]
    [EnableRateLimiting("auth-strict")]
    public async Task<ActionResult<EnableTwoFactorResponseDto>> EnableTwoFactor(
        [FromBody] EnableTwoFactorRequestDto request,
        CancellationToken cancellationToken)
    {
        var validationError = await ValidateRequestAsync(enableTwoFactorValidator, request, cancellationToken);
        if (validationError is not null)
            return validationError;

        if (!TryGetAuthenticatedUserId(out var userId, out var authError))
            return authError!;

        var email = User.FindFirstValue(ClaimTypes.Email);
        return ToActionResult(await authService.EnableTwoFactorAsync(userId, request, email, cancellationToken));
    }

    [HttpPost("2fa/disable")]
    [EndpointSummary("Turn off 2FA")]
    [Authorize(Policy = "AuthenticatedUser")]
    [EnableRateLimiting("auth-strict")]
    public async Task<IActionResult> DisableTwoFactor(
        [FromBody] DisableTwoFactorRequestDto request,
        CancellationToken cancellationToken)
    {
        var validationError = await ValidateRequestAsync(disableTwoFactorValidator, request, cancellationToken);
        if (validationError is not null)
            return validationError;

        if (!TryGetAuthenticatedUserId(out var userId, out var authError))
            return authError!;

        var email = User.FindFirstValue(ClaimTypes.Email);
        return ToNoContentOrError(await authService.DisableTwoFactorAsync(userId, request, email, cancellationToken));
    }

    [HttpPost("2fa/recovery-codes")]
    [EndpointSummary("Replace your 2FA recovery codes")]
    [Authorize(Policy = "AuthenticatedUser")]
    [EnableRateLimiting("auth-strict")]
    public async Task<ActionResult<EnableTwoFactorResponseDto>> RegenerateRecoveryCodes(
        [FromBody] RegenerateRecoveryCodesRequestDto request,
        CancellationToken cancellationToken)
    {
        var validationError = await ValidateRequestAsync(regenerateRecoveryCodesValidator, request, cancellationToken);
        if (validationError is not null)
            return validationError;

        if (!TryGetAuthenticatedUserId(out var userId, out var authError))
            return authError!;

        var email = User.FindFirstValue(ClaimTypes.Email);
        return ToActionResult(await authService.RegenerateRecoveryCodesAsync(userId, request, email, cancellationToken));
    }

    [HttpGet("me")]
    [EndpointSummary("Get your profile")]
    [Authorize(Policy = "AuthenticatedUser")]
    public async Task<ActionResult<UserProfileDto>> GetMe(CancellationToken cancellationToken)
    {
        if (!TryGetAuthenticatedUserId(out var userId, out var authError))
            return authError!;

        var email = User.FindFirstValue(ClaimTypes.Email);
        var authMethod = User.FindFirstValue("auth_method") ?? "unknown";

        var profile = await authService.GetProfileAsync(userId, email, authMethod, cancellationToken);
        if (profile is null)
        {
            return ToProblemResult(new ServiceError(
                ApiErrorCodes.AuthSessionInvalid,
                StatusCodes.Status401Unauthorized,
                "Session is no longer valid. Please sign in again."));
        }

        return Ok(profile);
    }

    [HttpPatch("profile")]
    [EndpointSummary("Update your profile")]
    [Authorize(Policy = "AuthenticatedUser")]
    public async Task<ActionResult<UserProfileDto>> UpdateProfile(
        [FromBody] UpdateProfileRequestDto request,
        CancellationToken cancellationToken)
    {
        var validationError = await ValidateRequestAsync(updateProfileValidator, request, cancellationToken);
        if (validationError is not null)
            return validationError;

        if (!TryGetAuthenticatedUserId(out var userId, out var authError))
            return authError!;

        var email = User.FindFirstValue(ClaimTypes.Email);
        var authMethod = User.FindFirstValue("auth_method") ?? "jwt";
        return ToActionResult(await authService.UpdateProfileAsync(userId, request, email, authMethod, cancellationToken));
    }

    [HttpPost("tokens")]
    [EndpointSummary("Create a personal access token")]
    [Authorize(Policy = "AuthenticatedUser")]
    public async Task<ActionResult<CreatedPatResponseDto>> CreateToken(
        [FromBody] CreatePatRequestDto request,
        CancellationToken cancellationToken)
    {
        var validationError = await ValidateRequestAsync(createPatValidator, request, cancellationToken);
        if (validationError is not null)
            return validationError;

        if (!TryGetAuthenticatedUserId(out var userId, out var authError))
            return authError!;

        var email = User.FindFirstValue(ClaimTypes.Email);
        return ToActionResult(await authService.CreatePatAsync(userId, request, email, cancellationToken));
    }

    [HttpPost("device/approve")]
    [EndpointSummary("Approve a tray app that asks to sign in from the browser")]
    [Authorize(Policy = "AuthenticatedUser")]
    public async Task<ActionResult<ApproveDeviceResponseDto>> ApproveDevice(
        [FromBody] ApproveDeviceRequestDto request,
        CancellationToken cancellationToken)
    {
        var validationError = await ValidateRequestAsync(approveDeviceValidator, request, cancellationToken);
        if (validationError is not null)
            return validationError;

        if (!TryGetAuthenticatedUserId(out var userId, out var authError))
            return authError!;

        return ToActionResult(await authService.ApproveDeviceAsync(userId, request, cancellationToken));
    }

    [HttpPost("device/token")]
    [EndpointSummary("Exchange an approved sign-in for a personal access token")]
    [AllowAnonymous]
    [EnableRateLimiting("auth-strict")]
    public async Task<ActionResult<CreatedPatResponseDto>> ConnectDevice(
        [FromBody] ConnectDeviceRequestDto request,
        CancellationToken cancellationToken)
    {
        var validationError = await ValidateRequestAsync(connectDeviceValidator, request, cancellationToken);
        if (validationError is not null)
            return validationError;

        return ToActionResult(await authService.ConnectDeviceAsync(request, cancellationToken));
    }

    [HttpGet("tokens")]
    [EndpointSummary("List your personal access tokens")]
    [Authorize(Policy = "AuthenticatedUser")]
    public async Task<ActionResult<List<PatSummaryDto>>> ListTokens(CancellationToken cancellationToken)
    {
        if (!TryGetAuthenticatedUserId(out var userId, out var authError))
            return authError!;

        var email = User.FindFirstValue(ClaimTypes.Email);
        var tokens = await authService.ListPatsAsync(userId, email, cancellationToken);
        return Ok(tokens);
    }

    [HttpDelete("tokens/{id:guid}")]
    [EndpointSummary("Revoke a personal access token")]
    [Authorize(Policy = "AuthenticatedUser")]
    public async Task<IActionResult> RevokeToken(Guid id, CancellationToken cancellationToken)
    {
        if (!TryGetAuthenticatedUserId(out var userId, out var authError))
            return authError!;

        var isAdmin = User.IsInRole("Admin");
        var revoked = await authService.RevokePatAsync(userId, id, isAdmin, cancellationToken);
        if (!revoked)
        {
            return ToProblemResult(new ServiceError(
                ApiErrorCodes.NotFound,
                StatusCodes.Status404NotFound,
                "Token not found."));
        }

        return NoContent();
    }
}
