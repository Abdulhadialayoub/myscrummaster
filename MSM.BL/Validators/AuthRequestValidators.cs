using FluentValidation;
using MSM.COMMON.Dtos;

namespace MSM.BL.Validators;

public class RegisterRequestValidator : AbstractValidator<RegisterRequestDto>
{
    public RegisterRequestValidator()
    {
        RuleFor(x => x.Email)
            .NotEmpty()
            .EmailAddress()
            .MaximumLength(320);

        RuleFor(x => x.Password)
            .NotEmpty()
            .MinimumLength(8)
            .MaximumLength(128);

        RuleFor(x => x.DisplayName)
            .MaximumLength(200);
    }
}

public class LoginRequestValidator : AbstractValidator<LoginRequestDto>
{
    public LoginRequestValidator()
    {
        RuleFor(x => x.Email)
            .NotEmpty()
            .EmailAddress()
            .MaximumLength(320);

        RuleFor(x => x.Password)
            .NotEmpty()
            .MaximumLength(128);
    }
}

public class CreatePatRequestValidator : AbstractValidator<CreatePatRequestDto>
{
    public CreatePatRequestValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty()
            .MinimumLength(2)
            .MaximumLength(100);

        RuleFor(x => x.ExpiryDays)
            .InclusiveBetween(1, 365);
    }
}

public class ApproveDeviceRequestValidator : AbstractValidator<ApproveDeviceRequestDto>
{
    public ApproveDeviceRequestValidator()
    {
        RuleFor(x => x.CodeChallenge)
            .NotEmpty()
            .Matches("^[A-Za-z0-9_-]{43}$");

        RuleFor(x => x.DeviceName)
            .NotEmpty()
            .MaximumLength(80);
    }
}

public class ConnectDeviceRequestValidator : AbstractValidator<ConnectDeviceRequestDto>
{
    public ConnectDeviceRequestValidator()
    {
        RuleFor(x => x.Code)
            .NotEmpty()
            .MaximumLength(4000);

        RuleFor(x => x.CodeVerifier)
            .NotEmpty()
            .Length(43, 128);
    }
}

public class VerifyTwoFactorLoginRequestValidator : AbstractValidator<VerifyTwoFactorLoginRequestDto>
{
    public VerifyTwoFactorLoginRequestValidator()
    {
        RuleFor(x => x.ChallengeToken)
            .NotEmpty()
            .MaximumLength(4096);

        RuleFor(x => x.Code)
            .NotEmpty()
            .MinimumLength(6)
            .MaximumLength(32);
    }
}

public class EnableTwoFactorRequestValidator : AbstractValidator<EnableTwoFactorRequestDto>
{
    public EnableTwoFactorRequestValidator()
    {
        RuleFor(x => x.Code)
            .NotEmpty()
            .Length(6)
            .Matches("^[0-9]{6}$")
            .WithMessage("Verification code must be a 6-digit number.");
    }
}

public class DisableTwoFactorRequestValidator : AbstractValidator<DisableTwoFactorRequestDto>
{
    public DisableTwoFactorRequestValidator()
    {
        RuleFor(x => x.CurrentPassword)
            .NotEmpty()
            .MaximumLength(128);

        RuleFor(x => x.Code)
            .NotEmpty()
            .MinimumLength(6)
            .MaximumLength(32);
    }
}

public class RegenerateRecoveryCodesRequestValidator : AbstractValidator<RegenerateRecoveryCodesRequestDto>
{
    public RegenerateRecoveryCodesRequestValidator()
    {
        RuleFor(x => x.CurrentPassword)
            .NotEmpty()
            .MaximumLength(128);

        RuleFor(x => x.Code)
            .NotEmpty()
            .Length(6)
            .Matches("^[0-9]{6}$")
            .WithMessage("Verification code must be a 6-digit number.");
    }
}

public class ForgotPasswordRequestValidator : AbstractValidator<ForgotPasswordRequestDto>
{
    public ForgotPasswordRequestValidator()
    {
        RuleFor(x => x.Email)
            .NotEmpty()
            .EmailAddress()
            .MaximumLength(320);
    }
}

public class ResetPasswordRequestValidator : AbstractValidator<ResetPasswordRequestDto>
{
    public ResetPasswordRequestValidator()
    {
        RuleFor(x => x.Email)
            .NotEmpty()
            .EmailAddress()
            .MaximumLength(320);

        RuleFor(x => x.Code)
            .NotEmpty()
            .Length(6)
            .Matches("^[0-9]{6}$")
            .WithMessage("Verification code must be a 6-digit number.");

        RuleFor(x => x.NewPassword)
            .NotEmpty()
            .MinimumLength(8)
            .MaximumLength(128);
    }
}

public class ChangePasswordRequestValidator : AbstractValidator<ChangePasswordRequestDto>
{
    public ChangePasswordRequestValidator()
    {
        RuleFor(x => x.CurrentPassword)
            .NotEmpty()
            .MaximumLength(128);

        RuleFor(x => x.NewPassword)
            .NotEmpty()
            .MinimumLength(8)
            .MaximumLength(128);
    }
}

public class UpdateProfileRequestValidator : AbstractValidator<UpdateProfileRequestDto>
{
    public UpdateProfileRequestValidator()
    {
        RuleFor(x => x.DisplayName)
            .MaximumLength(200);

        RuleFor(x => x.AzureUniqueName)
            .MaximumLength(320);
    }
}
