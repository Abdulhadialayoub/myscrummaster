using FluentValidation;
using MSM.COMMON.Dtos;

namespace MSM.BL.Validators;

public class UpdateUserRoleRequestValidator : AbstractValidator<UpdateUserRoleRequestDto>
{
    public UpdateUserRoleRequestValidator()
    {
        RuleFor(x => x.Role).GlobalRole();
    }
}

public class CreateUserRequestValidator : AbstractValidator<CreateUserRequestDto>
{
    public CreateUserRequestValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(320);
        RuleFor(x => x.DisplayName).MaximumLength(200);
        RuleFor(x => x.Role).GlobalRole();
    }
}

public class ActivityRetentionValidator : AbstractValidator<ActivityRetentionDto>
{
    public ActivityRetentionValidator()
    {
        RuleFor(x => x.Hours).InclusiveBetween(0, 24 * 365);
    }
}

internal static class GlobalRoleRule
{
    public static IRuleBuilderOptions<T, string> GlobalRole<T>(this IRuleBuilder<T, string> rule)
        => rule
            .NotEmpty()
            .Must(r => string.Equals(r?.Trim(), "Admin", StringComparison.OrdinalIgnoreCase)
                       || string.Equals(r?.Trim(), "Developer", StringComparison.OrdinalIgnoreCase))
            .WithMessage("Role must be Admin or Developer.");
}
