using FluentValidation;
using MSM.BL.Helpers;
using MSM.COMMON.Dtos;

namespace MSM.BL.Validators;

public class CreatePlanItemRequestValidator : AbstractValidator<CreatePlanItemRequestDto>
{
    private static readonly string[] AllowedPriorities = ["Low", "Medium", "High", "Critical"];

    public CreatePlanItemRequestValidator()
    {
        RuleFor(x => x.Title)
            .NotEmpty()
            .MinimumLength(2)
            .MaximumLength(200);

        RuleFor(x => x.Description)
            .MaximumLength(4000);

        RuleFor(x => x.AcceptanceCriteria)
            .MaximumLength(4000);

        RuleFor(x => x.Milestone)
            .MaximumLength(200);

        RuleFor(x => x.Section)
            .MaximumLength(200);

        RuleFor(x => x.Priority)
            .NotEmpty()
            .Must(p => AllowedPriorities.Contains(p, StringComparer.OrdinalIgnoreCase))
            .WithMessage("Priority must be Low, Medium, High, or Critical.");

        RuleFor(x => x.AssigneeEmail)
            .EmailAddress()
            .When(x => !string.IsNullOrWhiteSpace(x.AssigneeEmail));
    }
}

public class UpdatePlanItemRequestValidator : AbstractValidator<UpdatePlanItemRequestDto>
{
    public UpdatePlanItemRequestValidator()
    {
        RuleFor(x => x.Status)
            .IsInEnum()
            .When(x => x.Status.HasValue);

        RuleFor(x => x.Title)
            .MinimumLength(2)
            .MaximumLength(200)
            .When(x => !string.IsNullOrWhiteSpace(x.Title));

        RuleFor(x => x.Description)
            .MaximumLength(4000)
            .When(x => x.Description is not null);

        RuleFor(x => x.LinkedBranch)
            .MaximumLength(200)
            .When(x => x.LinkedBranch is not null);

        RuleFor(x => x.LinkedPrUrl)
            .MaximumLength(1000)
            .Must(PathAndTextHelper.IsSafeHttpUrl)
            .WithMessage("LinkedPrUrl must be a valid http or https URL.")
            .When(x => !string.IsNullOrWhiteSpace(x.LinkedPrUrl));

        RuleFor(x => x.AssigneeEmail)
            .EmailAddress()
            .MaximumLength(320)
            .When(x => !string.IsNullOrWhiteSpace(x.AssigneeEmail));
    }
}

public class ImportMarkdownPlanRequestValidator : AbstractValidator<ImportMarkdownPlanRequestDto>
{
    public ImportMarkdownPlanRequestValidator()
    {
        RuleFor(x => x.Markdown)
            .NotEmpty()
            .MaximumLength(20000);
    }
}

public class AzureDevOpsConfigRequestValidator : AbstractValidator<AzureDevOpsConfigRequestDto>
{
    public AzureDevOpsConfigRequestValidator()
    {
        RuleFor(x => x.OrganizationUrl)
            .NotEmpty()
            .MaximumLength(500)
            .Must(PathAndTextHelper.IsSafeExternalHttpsUrl)
            .WithMessage("OrganizationUrl must be a public https URL.");

        RuleFor(x => x.ProjectName)
            .NotEmpty()
            .MaximumLength(200);

        RuleFor(x => x.RepositoryName)
            .NotEmpty()
            .MaximumLength(200);
    }
}

public class PostMessageRequestValidator : AbstractValidator<PostMessageRequestDto>
{
    public PostMessageRequestValidator()
    {
        RuleFor(x => x.Text).NotEmpty().MaximumLength(2000);
    }
}
