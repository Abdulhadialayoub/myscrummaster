using System.Net;
using System.Net.Mail;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MSM.BL.Abstract;
using MSM.BL.Options;
using MSM.COMMON.Errors;
using MSM.COMMON.Results;

namespace MSM.BL.Concrete;

public class SmtpEmailSender(
    IOptions<SmtpOptions> options,
    ILogger<SmtpEmailSender> logger) : IEmailSender
{
    private readonly SmtpOptions _options = options.Value;

    public async Task<ServiceResult<bool>> SendPasswordResetCodeAsync(
        string toEmail,
        string? displayName,
        string code,
        DateTime expiresAtUtc,
        CancellationToken cancellationToken = default)
    {
        if (!_options.IsConfigured)
        {
            if (_options.AllowDevPreviewCode)
            {
                logger.LogInformation(
                    "SMTP is not configured (Development mode); generated password reset code for {Email} -> {Code} (Expires: {ExpiresAtUtc:O})",
                    toEmail,
                    code,
                    expiresAtUtc);
                return ServiceResult<bool>.Ok(false);
            }

            logger.LogWarning("SMTP is not configured and developer preview mode is disabled. Could not send email to {Email}", toEmail);
            return ServiceResult<bool>.Fail(
                ApiErrorCodes.EmailDeliveryFailed,
                503,
                "Email delivery service (SMTP) is not configured.");
        }

        try
        {
            using var client = new SmtpClient(_options.Host!, _options.Port)
            {
                EnableSsl = _options.EnableSsl,
                DeliveryMethod = SmtpDeliveryMethod.Network
            };

            if (!string.IsNullOrWhiteSpace(_options.Username))
            {
                client.Credentials = new NetworkCredential(_options.Username, _options.Password ?? string.Empty);
            }

            var from = new MailAddress(_options.FromAddress, _options.FromName);
            var to = string.IsNullOrWhiteSpace(displayName)
                ? new MailAddress(toEmail)
                : new MailAddress(toEmail, displayName);

            using var message = new MailMessage(from, to)
            {
                Subject = "MyScrumMaster — Password Reset Verification Code",
                IsBodyHtml = true,
                Body = $"""
                    <div style="font-family:Inter,Segoe UI,Arial,sans-serif;background:#09090B;color:#F4F4F5;padding:32px;border-radius:12px;">
                      <h2 style="margin:0 0 12px;font-size:18px;color:#FFFFFF;">Password Reset Request</h2>
                      <p style="margin:0 0 18px;font-size:14px;color:#A1A1AA;line-height:1.6;">
                        You requested a password reset code for your MyScrumMaster account. Use the 6-digit one-time code below within 15 minutes:
                      </p>
                      <div style="display:inline-block;padding:12px 24px;background:#111113;border:1px solid #27272A;border-radius:8px;font-family:Consolas,monospace;font-size:26px;font-weight:700;letter-spacing:6px;color:#FFFFFF;">
                        {WebUtility.HtmlEncode(code)}
                      </div>
                      <p style="margin:18px 0 0;font-size:12px;color:#71717A;">
                        If you did not request this, you can safely ignore this email.
                      </p>
                    </div>
                    """
            };

            await client.SendMailAsync(message, cancellationToken);
            return ServiceResult<bool>.Ok(true);
        }
        catch (Exception ex) when (ex is SmtpException or InvalidOperationException)
        {
            logger.LogWarning(ex, "Failed to send SMTP password reset email to {Email}", toEmail);
            return ServiceResult<bool>.Fail(
                ApiErrorCodes.EmailDeliveryFailed,
                503,
                "Email delivery service is currently unavailable. Please try again later.");
        }
    }
}
