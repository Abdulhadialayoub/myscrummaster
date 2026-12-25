using System.Globalization;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using MSM.BL.Abstract;
using MSM.BL.Helpers;
using MSM.BL.Options;
using MSM.COMMON.Dtos;
using MSM.COMMON.Errors;
using MSM.COMMON.Results;
using MSM.DAL.Abstract;
using MSM.DAL.Entities;

namespace MSM.BL.Concrete;

public class AuthService(
    IDeveloperRepository developerRepository,
    IPersonalAccessTokenRepository patRepository,
    IPasswordResetRepository passwordResetRepository,
    IEmailSender emailSender,
    IOptions<MsmOptions> options,
    IOptions<SmtpOptions> smtpOptions,
    TimeProvider timeProvider) : IAuthService
{
    public const string PatPrefix = "msm_pat_";
    public const string AccountDisabledMessage = "This account has been disabled. Contact your administrator.";
    public const string TwoFactorChallengePurpose = "2fa_challenge";
    private const string DeviceSignInPurpose = "device_sign_in";
    private const string CodeChallengeClaim = "code_challenge";
    public const string TokenPurposeClaim = "token_purpose";
    public static readonly Guid DefaultAdminId = Guid.Parse("00000000-0000-0000-0000-000000000001");

    private const int MaxResetFailedAttempts = 5;
    private readonly MsmOptions _options = options.Value;
    private readonly SmtpOptions _smtpOptions = smtpOptions.Value;

    public async Task<ServiceResult<AuthResponseDto>> RegisterAsync(
        RegisterRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var normalizedEmail = request.Email.Trim().ToLowerInvariant();
        var existing = await developerRepository.GetByEmailAsync(normalizedEmail, cancellationToken);
        if (existing is not null && !string.IsNullOrWhiteSpace(existing.PasswordHash))
        {
            return ServiceResult<AuthResponseDto>.Conflict(
                ApiErrorCodes.AuthEmailAlreadyExists,
                $"A developer with email '{normalizedEmail}' is already registered.");
        }

        if (existing?.DisabledAtUtc is not null)
            return AccountDisabled<AuthResponseDto>();

        var utcNow = timeProvider.GetUtcNow().UtcDateTime;
        var userCount = await developerRepository.CountAsync(cancellationToken);
        var role = userCount == 0 ? "Admin" : "Developer";

        DeveloperEntity developer;
        if (existing is not null)
        {
            existing.PasswordHash = PasswordHashHelper.HashPassword(request.Password);
            if (!string.IsNullOrWhiteSpace(request.DisplayName))
                existing.DisplayName = request.DisplayName.Trim();
            if (string.IsNullOrWhiteSpace(existing.Role))
                existing.Role = role;
            existing.LastSeenAtUtc = utcNow;
            await developerRepository.UpdateAsync(existing, cancellationToken);
            developer = existing;
        }
        else
        {
            developer = await developerRepository.CreateAsync(new DeveloperEntity
            {
                Id = Guid.NewGuid(),
                Email = normalizedEmail,
                DisplayName = string.IsNullOrWhiteSpace(request.DisplayName) ? null : request.DisplayName.Trim(),
                Role = role,
                PasswordHash = PasswordHashHelper.HashPassword(request.Password),
                CreatedAtUtc = utcNow,
                LastSeenAtUtc = utcNow
            }, cancellationToken);
        }

        return ServiceResult<AuthResponseDto>.Ok(IssueJwtResponse(developer, utcNow));
    }

    public async Task<ServiceResult<AuthResponseDto>> LoginAsync(
        LoginRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var normalizedEmail = request.Email.Trim().ToLowerInvariant();
        var developer = await developerRepository.GetByEmailAsync(normalizedEmail, cancellationToken);

        if (developer is null || !PasswordHashHelper.VerifyPassword(request.Password, developer.PasswordHash))
        {
            return ServiceResult<AuthResponseDto>.Unauthorized(
                ApiErrorCodes.AuthInvalidCredentials,
                "Invalid email or password.");
        }

        if (developer.DisabledAtUtc.HasValue)
            return AccountDisabled<AuthResponseDto>();

        var utcNow = timeProvider.GetUtcNow().UtcDateTime;
        if (developer.TwoFactorEnabled && !string.IsNullOrWhiteSpace(developer.TwoFactorSecretProtected))
        {
            var (challengeToken, challengeExpiresAt) = IssuePurposeToken(
                developer, utcNow, TimeSpan.FromMinutes(5), TwoFactorChallengePurpose);
            return ServiceResult<AuthResponseDto>.Ok(new AuthResponseDto(
                AccessToken: string.Empty,
                ExpiresAtUtc: challengeExpiresAt,
                User: ToUserProfile(developer, "2fa_pending"),
                RequiresTwoFactor: true,
                TwoFactorChallengeToken: challengeToken));
        }

        developer.LastSeenAtUtc = utcNow;
        await developerRepository.UpdateAsync(developer, cancellationToken);

        return ServiceResult<AuthResponseDto>.Ok(IssueJwtResponse(developer, utcNow));
    }

    public async Task<ServiceResult<AuthResponseDto>> VerifyTwoFactorLoginAsync(
        VerifyTwoFactorLoginRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var utcNow = timeProvider.GetUtcNow().UtcDateTime;
        if (ReadPurposeToken(request.ChallengeToken, utcNow, TwoFactorChallengePurpose, out var developerId) is null)
        {
            return ServiceResult<AuthResponseDto>.Unauthorized(
                ApiErrorCodes.AuthTwoFactorChallengeExpired,
                "Two-factor authentication session has expired or is invalid. Please sign in again.");
        }

        var developer = await developerRepository.GetByIdAsync(developerId, cancellationToken);
        if (developer is null
            || !developer.TwoFactorEnabled
            || !TotpHelper.TryUnprotectSecret(developer.TwoFactorSecretProtected, _options, out var secret))
        {
            return ServiceResult<AuthResponseDto>.Unauthorized(
                ApiErrorCodes.AuthTwoFactorNotConfigured,
                "Two-factor authentication is not configured for this account.");
        }

        if (!VerifyTotpOrConsumeRecoveryCode(developer, secret, request.Code, utcNow))
        {
            return ServiceResult<AuthResponseDto>.Unauthorized(
                ApiErrorCodes.AuthTwoFactorInvalidCode,
                "Invalid verification code.");
        }

        if (developer.DisabledAtUtc.HasValue)
            return AccountDisabled<AuthResponseDto>();

        developer.LastSeenAtUtc = utcNow;
        await developerRepository.UpdateAsync(developer, cancellationToken);

        return ServiceResult<AuthResponseDto>.Ok(IssueJwtResponse(developer, utcNow));
    }

    private static ServiceResult<T> AccountDisabled<T>()
        => ServiceResult<T>.Forbidden(ApiErrorCodes.AuthAccountDisabled, AccountDisabledMessage);

    public async Task<ServiceResult<TwoFactorStatusDto>> GetTwoFactorStatusAsync(
        Guid developerId,
        string? fallbackEmail = null,
        CancellationToken cancellationToken = default)
    {
        var developer = await ResolveDeveloperAsync(developerId, fallbackEmail, cancellationToken);
        if (developer is null)
        {
            return ServiceResult<TwoFactorStatusDto>.Unauthorized(
                ApiErrorCodes.AuthSessionInvalid,
                "Developer session is no longer valid. Please sign in again.");
        }

        var remaining = ParseRecoveryCodeHashes(developer.TwoFactorRecoveryCodesJson).Count;
        return ServiceResult<TwoFactorStatusDto>.Ok(new TwoFactorStatusDto(
            developer.TwoFactorEnabled,
            developer.TwoFactorEnabledAtUtc,
            remaining));
    }

    public async Task<ServiceResult<TwoFactorSetupResponseDto>> BeginTwoFactorSetupAsync(
        Guid developerId,
        string? fallbackEmail = null,
        CancellationToken cancellationToken = default)
    {
        var developer = await ResolveDeveloperAsync(developerId, fallbackEmail, cancellationToken);
        if (developer is null)
        {
            return ServiceResult<TwoFactorSetupResponseDto>.Unauthorized(
                ApiErrorCodes.AuthSessionInvalid,
                "Developer session is no longer valid. Please sign in again.");
        }

        if (developer.TwoFactorEnabled)
        {
            return ServiceResult<TwoFactorSetupResponseDto>.Conflict(
                ApiErrorCodes.AuthTwoFactorAlreadyEnabled,
                "Two-factor authentication is already enabled on this account.");
        }

        var secret = TotpHelper.GenerateSecretBase32();
        developer.TwoFactorPendingSecretProtected = TotpHelper.ProtectSecret(secret, _options.GetSecretEncryptionKey());
        await developerRepository.UpdateAsync(developer, cancellationToken);

        const string issuer = "MyScrumMaster";
        var otpAuthUri = TotpHelper.BuildOtpAuthUri(issuer, developer.Email, secret);

        return ServiceResult<TwoFactorSetupResponseDto>.Ok(new TwoFactorSetupResponseDto(
            secret,
            otpAuthUri,
            issuer,
            developer.Email));
    }

    public async Task<ServiceResult<EnableTwoFactorResponseDto>> EnableTwoFactorAsync(
        Guid developerId,
        EnableTwoFactorRequestDto request,
        string? fallbackEmail = null,
        CancellationToken cancellationToken = default)
    {
        var developer = await ResolveDeveloperAsync(developerId, fallbackEmail, cancellationToken);
        if (developer is null)
        {
            return ServiceResult<EnableTwoFactorResponseDto>.Unauthorized(
                ApiErrorCodes.AuthSessionInvalid,
                "Developer session is no longer valid. Please sign in again.");
        }

        if (developer.TwoFactorEnabled)
        {
            return ServiceResult<EnableTwoFactorResponseDto>.Conflict(
                ApiErrorCodes.AuthTwoFactorAlreadyEnabled,
                "Two-factor authentication is already enabled on this account.");
        }

        if (!TotpHelper.TryUnprotectSecret(developer.TwoFactorPendingSecretProtected, _options, out var pendingSecret))
        {
            return ServiceResult<EnableTwoFactorResponseDto>.BadRequest(
                ApiErrorCodes.AuthTwoFactorNotConfigured,
                "Start two-factor authentication setup first.");
        }

        var utcNow = timeProvider.GetUtcNow().UtcDateTime;
        if (!TryVerifyNonReplayedTotp(developer, pendingSecret, request.Code, utcNow))
        {
            return ServiceResult<EnableTwoFactorResponseDto>.BadRequest(
                ApiErrorCodes.AuthTwoFactorInvalidCode,
                "Invalid 6-digit code from your authenticator app.");
        }

        var recoveryCodes = TotpHelper.GenerateRecoveryCodes();
        var hashes = recoveryCodes
            .Select(code => ComputeSha256Hex(TotpHelper.NormalizeRecoveryCode(code)))
            .ToList();

        developer.TwoFactorEnabled = true;
        developer.TwoFactorSecretProtected = TotpHelper.ProtectSecret(pendingSecret, _options.GetSecretEncryptionKey());
        developer.TwoFactorPendingSecretProtected = null;
        developer.TwoFactorRecoveryCodesJson = JsonSerializer.Serialize(hashes);
        developer.TwoFactorEnabledAtUtc = utcNow;
        await developerRepository.UpdateAsync(developer, cancellationToken);

        return ServiceResult<EnableTwoFactorResponseDto>.Ok(new EnableTwoFactorResponseDto(true, recoveryCodes));
    }

    public async Task<ServiceResult> DisableTwoFactorAsync(
        Guid developerId,
        DisableTwoFactorRequestDto request,
        string? fallbackEmail = null,
        CancellationToken cancellationToken = default)
    {
        var developer = await ResolveDeveloperAsync(developerId, fallbackEmail, cancellationToken);
        if (developer is null)
        {
            return ServiceResult.Unauthorized(
                ApiErrorCodes.AuthSessionInvalid,
                "Developer session is no longer valid. Please sign in again.");
        }

        if (!developer.TwoFactorEnabled
            || !TotpHelper.TryUnprotectSecret(developer.TwoFactorSecretProtected, _options, out var secret))
        {
            return ServiceResult.BadRequest(
                ApiErrorCodes.AuthTwoFactorNotConfigured,
                "Two-factor authentication is not active on this account.");
        }

        if (!PasswordHashHelper.VerifyPassword(request.CurrentPassword, developer.PasswordHash))
        {
            return ServiceResult.BadRequest(
                ApiErrorCodes.AuthCurrentPasswordInvalid,
                "Current password is incorrect.");
        }

        var utcNow = timeProvider.GetUtcNow().UtcDateTime;
        if (!VerifyTotpOrConsumeRecoveryCode(developer, secret, request.Code, utcNow))
        {
            return ServiceResult.BadRequest(
                ApiErrorCodes.AuthTwoFactorInvalidCode,
                "Invalid verification code.");
        }

        developer.TwoFactorEnabled = false;
        developer.TwoFactorSecretProtected = null;
        developer.TwoFactorPendingSecretProtected = null;
        developer.TwoFactorRecoveryCodesJson = null;
        developer.TwoFactorEnabledAtUtc = null;
        await developerRepository.UpdateAsync(developer, cancellationToken);

        return ServiceResult.Ok();
    }

    public async Task<ServiceResult<EnableTwoFactorResponseDto>> RegenerateRecoveryCodesAsync(
        Guid developerId,
        RegenerateRecoveryCodesRequestDto request,
        string? fallbackEmail = null,
        CancellationToken cancellationToken = default)
    {
        var developer = await ResolveDeveloperAsync(developerId, fallbackEmail, cancellationToken);
        if (developer is null)
        {
            return ServiceResult<EnableTwoFactorResponseDto>.Unauthorized(
                ApiErrorCodes.AuthSessionInvalid,
                "Developer session is no longer valid. Please sign in again.");
        }

        if (!developer.TwoFactorEnabled
            || !TotpHelper.TryUnprotectSecret(developer.TwoFactorSecretProtected, _options, out var secret))
        {
            return ServiceResult<EnableTwoFactorResponseDto>.BadRequest(
                ApiErrorCodes.AuthTwoFactorNotConfigured,
                "Two-factor authentication is not active on this account.");
        }

        if (!PasswordHashHelper.VerifyPassword(request.CurrentPassword, developer.PasswordHash))
        {
            return ServiceResult<EnableTwoFactorResponseDto>.BadRequest(
                ApiErrorCodes.AuthCurrentPasswordInvalid,
                "Current password is incorrect.");
        }

        var utcNow = timeProvider.GetUtcNow().UtcDateTime;
        if (!TryVerifyNonReplayedTotp(developer, secret, request.Code, utcNow))
        {
            return ServiceResult<EnableTwoFactorResponseDto>.BadRequest(
                ApiErrorCodes.AuthTwoFactorInvalidCode,
                "Enter a valid authenticator code to regenerate recovery codes.");
        }

        var recoveryCodes = TotpHelper.GenerateRecoveryCodes();
        var hashes = recoveryCodes
            .Select(code => ComputeSha256Hex(TotpHelper.NormalizeRecoveryCode(code)))
            .ToList();

        developer.TwoFactorRecoveryCodesJson = JsonSerializer.Serialize(hashes);
        await developerRepository.UpdateAsync(developer, cancellationToken);

        return ServiceResult<EnableTwoFactorResponseDto>.Ok(new EnableTwoFactorResponseDto(true, recoveryCodes));
    }

    public async Task<ServiceResult<ForgotPasswordResponseDto>> RequestPasswordResetAsync(
        ForgotPasswordRequestDto request,
        CancellationToken cancellationToken = default)
    {
        const string genericMessage =
            "If this email address is registered, a 6-digit password reset code has been sent.";

        // Every answer below must be the same for known and unknown emails, or it reveals who has an account.
        if (!_smtpOptions.IsConfigured && !_smtpOptions.AllowDevPreviewCode)
        {
            return ServiceResult<ForgotPasswordResponseDto>.Fail(
                ApiErrorCodes.EmailDeliveryFailed,
                503,
                "Email delivery service (SMTP) is not configured.");
        }

        var utcNow = timeProvider.GetUtcNow().UtcDateTime;
        var expiresAt = utcNow.AddMinutes(15);

        var normalizedEmail = request.Email.Trim().ToLowerInvariant();
        var developer = await developerRepository.GetByEmailAsync(normalizedEmail, cancellationToken);
        if (developer is null)
        {
            return ServiceResult<ForgotPasswordResponseDto>.Ok(
                new ForgotPasswordResponseDto(genericMessage, ExpiresAtUtc: expiresAt));
        }

        await passwordResetRepository.InvalidateAllForDeveloperAsync(developer.Id, utcNow, cancellationToken);

        var code = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");
        var resetEntity = new PasswordResetCodeEntity
        {
            Id = Guid.NewGuid(),
            DeveloperId = developer.Id,
            Email = developer.Email,
            CodeHash = ComputeSha256Hex($"{developer.Email}:{code}"),
            CreatedAtUtc = utcNow,
            ExpiresAtUtc = expiresAt
        };

        await passwordResetRepository.AddAsync(resetEntity, cancellationToken);

        var sendResult = await emailSender.SendPasswordResetCodeAsync(
            developer.Email,
            developer.DisplayName,
            code,
            expiresAt,
            cancellationToken);

        // A failed send is logged by the sender.
        var previewCode = sendResult.IsSuccess && !sendResult.Value && _smtpOptions.AllowDevPreviewCode ? code : null;
        return ServiceResult<ForgotPasswordResponseDto>.Ok(
            new ForgotPasswordResponseDto(genericMessage, previewCode, expiresAt));
    }

    public async Task<ServiceResult> ResetPasswordAsync(
        ResetPasswordRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var normalizedEmail = request.Email.Trim().ToLowerInvariant();
        var utcNow = timeProvider.GetUtcNow().UtcDateTime;

        var developer = await developerRepository.GetByEmailAsync(normalizedEmail, cancellationToken);
        var activeCode = await passwordResetRepository.GetLatestActiveByEmailAsync(normalizedEmail, utcNow, cancellationToken);

        if (developer is null || activeCode is null)
        {
            return ServiceResult.BadRequest(
                ApiErrorCodes.AuthResetCodeExpired,
                "The password reset code is invalid or has expired. Please request a new code.");
        }

        var suppliedHash = ComputeSha256Hex($"{normalizedEmail}:{request.Code.Trim()}");
        var expectedBytes = Encoding.UTF8.GetBytes(activeCode.CodeHash);
        var suppliedBytes = Encoding.UTF8.GetBytes(suppliedHash);

        if (!CryptographicOperations.FixedTimeEquals(expectedBytes, suppliedBytes))
        {
            activeCode.FailedAttempts += 1;
            var lockedOut = activeCode.FailedAttempts >= MaxResetFailedAttempts;
            if (lockedOut)
                activeCode.UsedAtUtc = utcNow;

            await passwordResetRepository.UpdateAsync(activeCode, cancellationToken);

            return ServiceResult.BadRequest(
                ApiErrorCodes.AuthResetCodeInvalid,
                lockedOut
                    ? "Too many invalid attempts. Please request a new reset code."
                    : "Invalid verification code.");
        }

        activeCode.UsedAtUtc = utcNow;
        await passwordResetRepository.UpdateAsync(activeCode, cancellationToken);

        developer.PasswordHash = PasswordHashHelper.HashPassword(request.NewPassword);
        developer.TokensValidAfterUtc = utcNow;
        developer.LastSeenAtUtc = utcNow;
        await developerRepository.UpdateAsync(developer, cancellationToken);

        return ServiceResult.Ok();
    }

    public async Task<ServiceResult> ChangePasswordAsync(
        Guid developerId,
        ChangePasswordRequestDto request,
        string? fallbackEmail = null,
        CancellationToken cancellationToken = default)
    {
        var developer = await ResolveDeveloperAsync(developerId, fallbackEmail, cancellationToken);
        if (developer is null)
        {
            return ServiceResult.Unauthorized(
                ApiErrorCodes.AuthSessionInvalid,
                "Developer session is no longer valid. Please sign in again.");
        }

        if (!PasswordHashHelper.VerifyPassword(request.CurrentPassword, developer.PasswordHash))
        {
            return ServiceResult.BadRequest(
                ApiErrorCodes.AuthCurrentPasswordInvalid,
                "Current password is incorrect.");
        }

        var utcNow = timeProvider.GetUtcNow().UtcDateTime;
        developer.PasswordHash = PasswordHashHelper.HashPassword(request.NewPassword);
        developer.TokensValidAfterUtc = utcNow;
        developer.LastSeenAtUtc = utcNow;
        await developerRepository.UpdateAsync(developer, cancellationToken);

        return ServiceResult.Ok();
    }

    public async Task EnsureDefaultAdminAsync(CancellationToken cancellationToken = default)
    {
        // Without a configured password there is no seeded account; the first registered user becomes Admin instead.
        if (!_options.SeedDefaultAdmin || string.IsNullOrWhiteSpace(_options.DefaultAdminPassword))
            return;

        var email = _options.DefaultAdminEmail.Trim().ToLowerInvariant();
        var utcNow = timeProvider.GetUtcNow().UtcDateTime;
        var existing = await developerRepository.GetByEmailAsync(email, cancellationToken);
        if (existing is not null)
        {
            // An Admin keeps the password they chose, so a restart never resets it.
            if (existing.Role == "Admin")
                return;

            // Emails are not verified at sign-up, so whoever registered this one must lose access before it becomes Admin.
            existing.Role = "Admin";
            existing.PasswordHash = PasswordHashHelper.HashPassword(_options.DefaultAdminPassword);
            existing.TokensValidAfterUtc = utcNow;
            existing.DisabledAtUtc = null;
            existing.TwoFactorEnabled = false;
            existing.TwoFactorSecretProtected = null;
            existing.TwoFactorPendingSecretProtected = null;
            existing.TwoFactorRecoveryCodesJson = null;
            existing.TwoFactorEnabledAtUtc = null;
            await developerRepository.UpdateAsync(existing, cancellationToken);
            return;
        }

        var isDefaultIdFree = await developerRepository.GetByIdAsync(DefaultAdminId, cancellationToken) is null;
        await developerRepository.CreateAsync(new DeveloperEntity
        {
            Id = isDefaultIdFree ? DefaultAdminId : Guid.NewGuid(),
            Email = email,
            DisplayName = "MSM Admin",
            Role = "Admin",
            PasswordHash = PasswordHashHelper.HashPassword(_options.DefaultAdminPassword),
            CreatedAtUtc = utcNow,
            LastSeenAtUtc = utcNow
        }, cancellationToken);
    }

    public async Task<UserProfileDto?> GetProfileAsync(
        Guid developerId,
        string? email,
        string authMethod,
        CancellationToken cancellationToken = default)
    {
        var developer = await ResolveDeveloperAsync(developerId, email, cancellationToken);
        return developer is null
            ? null
            : ToUserProfile(developer, authMethod);
    }

    public async Task<ServiceResult<UserProfileDto>> UpdateProfileAsync(
        Guid developerId,
        UpdateProfileRequestDto request,
        string? fallbackEmail = null,
        string authMethod = "jwt",
        CancellationToken cancellationToken = default)
    {
        var developer = await ResolveDeveloperAsync(developerId, fallbackEmail, cancellationToken);
        if (developer is null)
        {
            return ServiceResult<UserProfileDto>.Unauthorized(
                ApiErrorCodes.AuthSessionInvalid,
                "Developer session is no longer valid. Please sign in again.");
        }

        developer.DisplayName = string.IsNullOrWhiteSpace(request.DisplayName)
            ? null
            : request.DisplayName.Trim();
        developer.AzureUniqueName = string.IsNullOrWhiteSpace(request.AzureUniqueName)
            ? null
            : request.AzureUniqueName.Trim();
        developer.LastSeenAtUtc = timeProvider.GetUtcNow().UtcDateTime;

        await developerRepository.UpdateAsync(developer, cancellationToken);
        return ServiceResult<UserProfileDto>.Ok(ToUserProfile(developer, authMethod));
    }

    public async Task<ServiceResult<CreatedPatResponseDto>> CreatePatAsync(
        Guid developerId,
        CreatePatRequestDto request,
        string? fallbackEmail = null,
        CancellationToken cancellationToken = default)
    {
        var developer = await ResolveDeveloperAsync(developerId, fallbackEmail, cancellationToken);
        if (developer is null)
        {
            return ServiceResult<CreatedPatResponseDto>.Unauthorized(
                ApiErrorCodes.AuthSessionInvalid,
                "Developer session is no longer valid. Please sign in again.");
        }

        var utcNow = timeProvider.GetUtcNow().UtcDateTime;
        var expiresAt = utcNow.AddDays(Math.Clamp(request.ExpiryDays, 1, 365));
        var randomBytes = RandomNumberGenerator.GetBytes(32);
        var secretPart = WebEncodersBase64UrlEncode(randomBytes);
        var plainText = $"{PatPrefix}{secretPart}";
        var tokenPrefix = plainText[..Math.Min(16, plainText.Length)];
        var tokenHash = ComputeSha256Hex(plainText);

        var entity = new PersonalAccessTokenEntity
        {
            Id = Guid.NewGuid(),
            DeveloperId = developer.Id,
            DeveloperEmail = developer.Email,
            Name = request.Name.Trim(),
            TokenPrefix = tokenPrefix,
            TokenHash = tokenHash,
            CreatedAtUtc = utcNow,
            ExpiresAtUtc = expiresAt
        };

        await patRepository.AddAsync(entity, cancellationToken);

        return ServiceResult<CreatedPatResponseDto>.Ok(new CreatedPatResponseDto(
            entity.Id,
            entity.Name,
            entity.TokenPrefix,
            plainText,
            entity.CreatedAtUtc,
            entity.ExpiresAtUtc));
    }

    public async Task<ServiceResult<ApproveDeviceResponseDto>> ApproveDeviceAsync(
        Guid developerId,
        ApproveDeviceRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var developer = await developerRepository.GetByIdAsync(developerId, cancellationToken);
        if (developer is null)
        {
            return ServiceResult<ApproveDeviceResponseDto>.Unauthorized(
                ApiErrorCodes.AuthSessionInvalid,
                "Developer session is no longer valid. Please sign in again.");
        }

        var (code, expiresAt) = IssuePurposeToken(
            developer,
            timeProvider.GetUtcNow().UtcDateTime,
            TimeSpan.FromMinutes(2),
            DeviceSignInPurpose,
            new Claim(CodeChallengeClaim, request.CodeChallenge),
            new Claim(JwtRegisteredClaimNames.Name, request.DeviceName.Trim()));
        return ServiceResult<ApproveDeviceResponseDto>.Ok(new ApproveDeviceResponseDto(code, expiresAt));
    }

    // shortcut: a code is not marked as used, but only the app holding the verifier can use it, for two minutes; store codes if that must be strict.
    public async Task<ServiceResult<CreatedPatResponseDto>> ConnectDeviceAsync(
        ConnectDeviceRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var utcNow = timeProvider.GetUtcNow().UtcDateTime;
        var principal = ReadPurposeToken(request.Code, utcNow, DeviceSignInPurpose, out var developerId);
        var challenge = WebEncodersBase64UrlEncode(SHA256.HashData(Encoding.UTF8.GetBytes(request.CodeVerifier)));
        var developer = principal is not null && principal.FindFirst(CodeChallengeClaim)?.Value == challenge
            ? await developerRepository.GetByIdAsync(developerId, cancellationToken)
            : null;
        if (developer is null)
        {
            return ServiceResult<CreatedPatResponseDto>.BadRequest(
                ApiErrorCodes.BadRequest,
                "This sign-in request is not valid or has expired. Start again from the app.");
        }

        if (developer.DisabledAtUtc.HasValue)
            return AccountDisabled<CreatedPatResponseDto>();

        var deviceName = principal!.FindFirst(JwtRegisteredClaimNames.Name)?.Value;
        return await CreatePatAsync(developer.Id, new CreatePatRequestDto($"Tray on {deviceName}"), cancellationToken: cancellationToken);
    }

    public async Task<List<PatSummaryDto>> ListPatsAsync(
        Guid developerId,
        string? fallbackEmail = null,
        CancellationToken cancellationToken = default)
    {
        var developer = await ResolveDeveloperAsync(developerId, fallbackEmail, cancellationToken);
        var effectiveId = developer?.Id ?? developerId;
        var tokens = await patRepository.GetByDeveloperAsync(effectiveId, cancellationToken);
        return tokens.Select(t => new PatSummaryDto(
                t.Id,
                t.Name,
                t.TokenPrefix,
                t.CreatedAtUtc,
                t.LastUsedAtUtc,
                t.ExpiresAtUtc,
                t.RevokedAtUtc.HasValue))
            .ToList();
    }

    private async Task<DeveloperEntity?> ResolveDeveloperAsync(
        Guid developerId,
        string? fallbackEmail,
        CancellationToken cancellationToken)
    {
        var byId = await developerRepository.GetByIdAsync(developerId, cancellationToken);
        if (byId is not null)
            return byId;

        if (!string.IsNullOrWhiteSpace(fallbackEmail))
            return await developerRepository.GetByEmailAsync(fallbackEmail, cancellationToken);

        return null;
    }

    public Task<bool> RevokePatAsync(
        Guid requesterDeveloperId,
        Guid tokenId,
        bool isAdmin,
        CancellationToken cancellationToken = default)
    {
        var utcNow = timeProvider.GetUtcNow().UtcDateTime;
        return patRepository.RevokeAsync(tokenId, requesterDeveloperId, isAdmin, utcNow, cancellationToken);
    }

    public async Task<ServiceResult<DeveloperEntity>> ValidatePatAsync(string rawToken, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(rawToken) || !rawToken.StartsWith(PatPrefix, StringComparison.Ordinal))
            return InvalidPat();

        var hash = ComputeSha256Hex(rawToken);
        var token = await patRepository.GetByHashAsync(hash, cancellationToken);
        if (token is null)
            return InvalidPat();

        var utcNow = timeProvider.GetUtcNow().UtcDateTime;
        if (token.RevokedAtUtc.HasValue || token.ExpiresAtUtc <= utcNow)
            return InvalidPat();

        var developer = await developerRepository.GetByIdAsync(token.DeveloperId, cancellationToken);
        if (developer is null)
            return InvalidPat();

        if (developer.TokensValidAfterUtc.HasValue && token.CreatedAtUtc < developer.TokensValidAfterUtc.Value)
            return InvalidPat();

        if (developer.DisabledAtUtc.HasValue)
            return AccountDisabled<DeveloperEntity>();

        await patRepository.TouchLastUsedAsync(token.Id, utcNow, cancellationToken);
        return ServiceResult<DeveloperEntity>.Ok(developer);
    }

    private static ServiceResult<DeveloperEntity> InvalidPat()
        => ServiceResult<DeveloperEntity>.Unauthorized(ApiErrorCodes.AuthSessionInvalid, "Invalid, expired, or revoked personal access token.");

    private static bool TryVerifyNonReplayedTotp(
        DeveloperEntity developer,
        string secret,
        string rawCode,
        DateTime utcNow)
    {
        if (!TotpHelper.TryVerifyCode(secret, rawCode, utcNow, out var matchedStep))
            return false;

        if (developer.LastTotpStepUsed.HasValue && matchedStep <= developer.LastTotpStepUsed.Value)
            return false;

        developer.LastTotpStepUsed = matchedStep;
        return true;
    }

    private static bool VerifyTotpOrConsumeRecoveryCode(
        DeveloperEntity developer,
        string secret,
        string rawCode,
        DateTime utcNow)
    {
        if (TryVerifyNonReplayedTotp(developer, secret, rawCode, utcNow))
            return true;

        var normalizedRecovery = TotpHelper.NormalizeRecoveryCode(rawCode);
        if (normalizedRecovery.Length < 6)
            return false;

        var recoveryHash = ComputeSha256Hex(normalizedRecovery);
        var hashes = ParseRecoveryCodeHashes(developer.TwoFactorRecoveryCodesJson);
        if (hashes.Count == 0)
            return false;

        var inputBytes = Encoding.UTF8.GetBytes(recoveryHash);
        var matchedIndex = -1;
        for (var i = 0; i < hashes.Count; i++)
        {
            var candidateBytes = Encoding.UTF8.GetBytes(hashes[i]);
            if (candidateBytes.Length == inputBytes.Length
                && CryptographicOperations.FixedTimeEquals(candidateBytes, inputBytes))
            {
                matchedIndex = i;
                break;
            }
        }

        if (matchedIndex < 0)
            return false;

        hashes.RemoveAt(matchedIndex);
        developer.TwoFactorRecoveryCodesJson = JsonSerializer.Serialize(hashes);
        return true;
    }

    private static List<string> ParseRecoveryCodeHashes(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return [];

        try
        {
            return JsonSerializer.Deserialize<List<string>>(json) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    /// <summary>A short-lived signed token for one purpose. It is never accepted as a session.</summary>
    private (string Token, DateTime ExpiresAtUtc) IssuePurposeToken(
        DeveloperEntity developer,
        DateTime utcNow,
        TimeSpan lifetime,
        string purpose,
        params Claim[] extraClaims)
    {
        var expiresAt = utcNow.Add(lifetime);
        var descriptor = new JwtSecurityToken(
            issuer: _options.JwtIssuer,
            audience: _options.JwtAudience,
            claims:
            [
                new(JwtRegisteredClaimNames.Sub, developer.Id.ToString()),
                new(ClaimTypes.NameIdentifier, developer.Id.ToString()),
                new(JwtRegisteredClaimNames.Email, developer.Email),
                new(TokenPurposeClaim, purpose),
                .. extraClaims
            ],
            notBefore: utcNow,
            expires: expiresAt,
            signingCredentials: new SigningCredentials(GetSigningKey(_options.JwtSigningKey), SecurityAlgorithms.HmacSha256));

        return (new JwtSecurityTokenHandler().WriteToken(descriptor), expiresAt);
    }

    private ClaimsPrincipal? ReadPurposeToken(string token, DateTime utcNow, string purpose, out Guid developerId)
    {
        developerId = Guid.Empty;
        if (string.IsNullOrWhiteSpace(token))
            return null;

        var parameters = new TokenValidationParameters
        {
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = GetSigningKey(_options.JwtSigningKey),
            ValidateIssuer = true,
            ValidIssuer = _options.JwtIssuer,
            ValidateAudience = true,
            ValidAudience = _options.JwtAudience,
            ValidateLifetime = true,
            LifetimeValidator = (_, expires, _, _) => expires.HasValue && expires.Value > utcNow,
            ClockSkew = TimeSpan.Zero
        };

        try
        {
            var principal = new JwtSecurityTokenHandler().ValidateToken(token, parameters, out _);
            if (!string.Equals(principal.FindFirst(TokenPurposeClaim)?.Value, purpose, StringComparison.Ordinal))
                return null;

            var sub = principal.FindFirst(ClaimTypes.NameIdentifier)?.Value
                      ?? principal.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;

            return Guid.TryParse(sub, out developerId) ? principal : null;
        }
        catch (SecurityTokenException)
        {
            return null;
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    private AuthResponseDto IssueJwtResponse(DeveloperEntity developer, DateTime utcNow)
    {
        var signingKey = GetSigningKey(_options.JwtSigningKey);
        var expiresAt = utcNow.AddMinutes(Math.Max(15, _options.JwtExpirationMinutes));

        var issuedAtUnix = new DateTimeOffset(DateTime.SpecifyKind(utcNow, DateTimeKind.Utc))
            .ToUnixTimeSeconds()
            .ToString(CultureInfo.InvariantCulture);

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, developer.Id.ToString()),
            new(ClaimTypes.NameIdentifier, developer.Id.ToString()),
            new(JwtRegisteredClaimNames.Email, developer.Email),
            new(ClaimTypes.Email, developer.Email),
            new(ClaimTypes.Role, developer.Role),
            new(JwtRegisteredClaimNames.Iat, issuedAtUnix, ClaimValueTypes.Integer64),
            new("auth_method", "jwt")
        };

        if (!string.IsNullOrWhiteSpace(developer.DisplayName))
            claims.Add(new Claim(ClaimTypes.Name, developer.DisplayName));

        var credentials = new SigningCredentials(signingKey, SecurityAlgorithms.HmacSha256);
        var descriptor = new JwtSecurityToken(
            issuer: _options.JwtIssuer,
            audience: _options.JwtAudience,
            claims: claims,
            notBefore: utcNow,
            expires: expiresAt,
            signingCredentials: credentials);

        var accessToken = new JwtSecurityTokenHandler().WriteToken(descriptor);

        return new AuthResponseDto(
            accessToken,
            expiresAt,
            ToUserProfile(developer, "jwt"));
    }

    private static UserProfileDto ToUserProfile(DeveloperEntity developer, string authMethod)
        => new(
            developer.Id,
            developer.Email,
            developer.DisplayName,
            developer.Role,
            authMethod,
            developer.TwoFactorEnabled,
            developer.AzureUniqueName,
            developer.CreatedAtUtc,
            developer.LastSeenAtUtc);

    public static SymmetricSecurityKey GetSigningKey(string key)
    {
        if (string.IsNullOrWhiteSpace(key) || Encoding.UTF8.GetByteCount(key) < 32)
            throw new InvalidOperationException("Msm__JwtSigningKey must be at least 32 bytes long.");

        return new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key));
    }

    public static string ComputeSha256Hex(string input)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(input));
        return Convert.ToHexString(bytes);
    }

    private static string WebEncodersBase64UrlEncode(byte[] bytes)
        => Convert.ToBase64String(bytes)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
}
