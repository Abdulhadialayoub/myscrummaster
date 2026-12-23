using MSM.COMMON.Results;

namespace MSM.BL.Abstract;

public interface IEmailSender
{
    Task<ServiceResult<bool>> SendPasswordResetCodeAsync(
        string toEmail,
        string? displayName,
        string code,
        DateTime expiresAtUtc,
        CancellationToken cancellationToken = default);
}
