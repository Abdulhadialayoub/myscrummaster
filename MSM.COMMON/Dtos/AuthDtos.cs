namespace MSM.COMMON.Dtos;

public record RegisterRequestDto(
    string Email,
    string Password,
    string? DisplayName
);

public record LoginRequestDto(
    string Email,
    string Password
);

public record UserProfileDto(
    Guid Id,
    string Email,
    string? DisplayName,
    string Role,
    string AuthMethod,
    bool TwoFactorEnabled = false,
    string? AzureUniqueName = null,
    DateTime? CreatedAtUtc = null,
    DateTime? LastSeenAtUtc = null
);

public record UpdateProfileRequestDto(
    string? DisplayName,
    string? AzureUniqueName
);

public record AuthResponseDto(
    string AccessToken,
    DateTime ExpiresAtUtc,
    UserProfileDto User,
    bool RequiresTwoFactor = false,
    string? TwoFactorChallengeToken = null
);

public record VerifyTwoFactorLoginRequestDto(
    string ChallengeToken,
    string Code
);

public record TwoFactorStatusDto(
    bool Enabled,
    DateTime? EnabledAtUtc,
    int RemainingRecoveryCodes
);

public record TwoFactorSetupResponseDto(
    string ManualKey,
    string OtpAuthUri,
    string Issuer,
    string AccountEmail
);

public record EnableTwoFactorRequestDto(
    string Code
);

public record EnableTwoFactorResponseDto(
    bool Enabled,
    List<string> RecoveryCodes
);

public record DisableTwoFactorRequestDto(
    string CurrentPassword,
    string Code
);

public record RegenerateRecoveryCodesRequestDto(
    string CurrentPassword,
    string Code
);

public record ForgotPasswordRequestDto(
    string Email
);

public record ForgotPasswordResponseDto(
    string Message,
    string? DevPreviewCode = null,
    DateTime? ExpiresAtUtc = null
);

public record ResetPasswordRequestDto(
    string Email,
    string Code,
    string NewPassword
);

public record ChangePasswordRequestDto(
    string CurrentPassword,
    string NewPassword
);

public record CreatePatRequestDto(
    string Name,
    int ExpiryDays = 90
);

public record CreatedPatResponseDto(
    Guid Id,
    string Name,
    string TokenPrefix,
    string PlainTextToken,
    DateTime CreatedAtUtc,
    DateTime ExpiresAtUtc
);

/// <param name="CodeChallenge">Base64url SHA-256 of a secret that never leaves the app that asks to connect.</param>
public record ApproveDeviceRequestDto(
    string CodeChallenge,
    string DeviceName
);

public record ApproveDeviceResponseDto(
    string Code,
    DateTime ExpiresAtUtc
);

public record ConnectDeviceRequestDto(
    string Code,
    string CodeVerifier
);

public record PatSummaryDto(
    Guid Id,
    string Name,
    string TokenPrefix,
    DateTime CreatedAtUtc,
    DateTime? LastUsedAtUtc,
    DateTime ExpiresAtUtc,
    bool IsRevoked
);
