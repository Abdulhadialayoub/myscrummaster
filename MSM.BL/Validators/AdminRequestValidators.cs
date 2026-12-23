using FluentValidation;
using MSM.COMMON.Dtos;

namespace MSM.BL.Validators;

public class UpdateUserRoleRequestValidator : AbstractValidator<UpdateUserRoleRequestDto>
{
    public UpdateUserRoleRequestValidator()
    {
        RuleFor(x => x.Role)
            .NotEmpty()
            .Must(r => string.Equals(r?.Trim(), "Admin", StringComparison.OrdinalIgnoreCase)
                       || string.Equals(r?.Trim(), "Developer", StringComparison.OrdinalIgnoreCase))
            .WithMessage("Role must be Admin or Developer.");
    }
}
