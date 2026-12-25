using MSM.COMMON.Dtos;
using MSM.COMMON.Results;
using MSM.DAL.Entities;

namespace MSM.BL.Abstract;

public interface IAuthService
{
    Task<ServiceResult<AuthResponseDto>> RegisterAsync(RegisterRequestDto request, CancellationToken cancellationToken = default);
    Task<ServiceResult<AuthResponseDto>> LoginAsync(LoginRequestDto request, CancellationToken cancellationToken = default);
    Task EnsureDefaultAdminAsync(CancellationToken cancellationToken = default);
    Task<UserProfileDto?> GetProfileAsync(Guid developerId, string? email, string authMethod, CancellationToken cancellationToken = default);
    Task<ServiceResult<UserProfileDto>> UpdateProfileAsync(Guid developerId, UpdateProfileRequestDto request, string? fallbackEmail = null, string authMethod = "jwt", CancellationToken cancellationToken = default);
    Task<ServiceResult<CreatedPatResponseDto>> CreatePatAsync(Guid developerId, CreatePatRequestDto request, string? fallbackEmail = null, CancellationToken cancellationToken = default);
    Task<ServiceResult<ApproveDeviceResponseDto>> ApproveDeviceAsync(Guid developerId, ApproveDeviceRequestDto request, CancellationToken cancellationToken = default);
    Task<ServiceResult<CreatedPatResponseDto>> ConnectDeviceAsync(ConnectDeviceRequestDto request, CancellationToken cancellationToken = default);
    Task<List<PatSummaryDto>> ListPatsAsync(Guid developerId, string? fallbackEmail = null, CancellationToken cancellationToken = default);
    Task<bool> RevokePatAsync(Guid requesterDeveloperId, Guid tokenId, bool isAdmin, CancellationToken cancellationToken = default);
    Task<ServiceResult<DeveloperEntity>> ValidatePatAsync(string rawToken, CancellationToken cancellationToken = default);
    Task<ServiceResult<AuthResponseDto>> VerifyTwoFactorLoginAsync(VerifyTwoFactorLoginRequestDto request, CancellationToken cancellationToken = default);
    Task<ServiceResult<TwoFactorStatusDto>> GetTwoFactorStatusAsync(Guid developerId, string? fallbackEmail = null, CancellationToken cancellationToken = default);
    Task<ServiceResult<TwoFactorSetupResponseDto>> BeginTwoFactorSetupAsync(Guid developerId, string? fallbackEmail = null, CancellationToken cancellationToken = default);
    Task<ServiceResult<EnableTwoFactorResponseDto>> EnableTwoFactorAsync(Guid developerId, EnableTwoFactorRequestDto request, string? fallbackEmail = null, CancellationToken cancellationToken = default);
    Task<ServiceResult> DisableTwoFactorAsync(Guid developerId, DisableTwoFactorRequestDto request, string? fallbackEmail = null, CancellationToken cancellationToken = default);
    Task<ServiceResult<EnableTwoFactorResponseDto>> RegenerateRecoveryCodesAsync(Guid developerId, RegenerateRecoveryCodesRequestDto request, string? fallbackEmail = null, CancellationToken cancellationToken = default);
    Task<ServiceResult<ForgotPasswordResponseDto>> RequestPasswordResetAsync(ForgotPasswordRequestDto request, CancellationToken cancellationToken = default);
    Task<ServiceResult> ResetPasswordAsync(ResetPasswordRequestDto request, CancellationToken cancellationToken = default);
    Task<ServiceResult> ChangePasswordAsync(Guid developerId, ChangePasswordRequestDto request, string? fallbackEmail = null, CancellationToken cancellationToken = default);
}
