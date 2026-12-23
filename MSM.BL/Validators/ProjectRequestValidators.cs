using FluentValidation;
using MSM.COMMON.Dtos;

namespace MSM.BL.Validators;

public class CreateProjectRequestValidator : AbstractValidator<CreateProjectRequestDto>
{
    public CreateProjectRequestValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty()
            .MinimumLength(2)
            .MaximumLength(150);

        RuleFor(x => x.RepositoryName)
            .NotEmpty()
            .MinimumLength(2)
            .MaximumLength(200);

        RuleFor(x => x.Description)
            .MaximumLength(1000);
    }
}

public class AddProjectMemberRequestValidator : AbstractValidator<AddProjectMemberRequestDto>
{
    private static readonly string[] AllowedRoles = ["Owner", "Maintainer", "Member"];

    public AddProjectMemberRequestValidator()
    {
        RuleFor(x => x.Email)
            .NotEmpty()
            .EmailAddress()
            .MaximumLength(320);

        RuleFor(x => x.DisplayName)
            .MaximumLength(200);

        RuleFor(x => x.Role)
            .NotEmpty()
            .Must(r => AllowedRoles.Contains(r, StringComparer.OrdinalIgnoreCase))
            .WithMessage("Role must be Owner, Maintainer, or Member.");
    }
}

public class JoinProjectByCodeRequestValidator : AbstractValidator<JoinProjectByCodeRequestDto>
{
    public JoinProjectByCodeRequestValidator()
    {
        RuleFor(x => x.InviteCode)
            .NotEmpty()
            .MinimumLength(4)
            .MaximumLength(40);
    }
}
