using FluentValidation;
using MSM.COMMON.Dtos;

namespace MSM.BL.Validators;

public class DeveloperHeartbeatValidator : AbstractValidator<DeveloperHeartbeatDto>
{
    public DeveloperHeartbeatValidator()
    {
        RuleFor(x => x.DeveloperEmail)
            .NotEmpty()
            .EmailAddress()
            .MaximumLength(320);

        RuleFor(x => x.RepositoryName)
            .NotEmpty()
            .MaximumLength(200);

        RuleFor(x => x.ActiveBranch)
            .NotEmpty()
            .MaximumLength(300);

        RuleFor(x => x.ModifiedFiles)
            .NotNull()
            .Must(files => files.Count <= 500)
            .WithMessage("ModifiedFiles cannot exceed 500 entries in a single heartbeat.");

        RuleForEach(x => x.ModifiedFiles).ChildRules(file =>
        {
            file.RuleFor(f => f.RelativePath)
                .NotEmpty()
                .MaximumLength(500);
        });

        RuleFor(x => x.Agent!).ChildRules(agent =>
        {
            agent.RuleFor(a => a.Id).NotEmpty().MaximumLength(64);
            agent.RuleFor(a => a.Name).NotEmpty().MaximumLength(100);
            agent.RuleFor(a => a.Tasks)
                .Must(tasks => tasks is not null && tasks.Count <= 100 && tasks.TrueForAll(t => t is not null && t.Length <= 2000))
                .WithMessage("Agent tasks cannot exceed 100 entries of 2000 characters.");
            agent.RuleFor(a => a.Files)
                .Must(files => files is not null && files.Count <= 100)
                .WithMessage("Agent files cannot exceed 100 entries.");
        }).When(x => x.Agent is not null);
    }
}

public class TaskClaimRequestValidator : AbstractValidator<TaskClaimRequestDto>
{
    public TaskClaimRequestValidator()
    {
        RuleFor(x => x.DeveloperEmail)
            .NotEmpty()
            .EmailAddress()
            .MaximumLength(320);

        RuleFor(x => x.RepositoryName)
            .NotEmpty()
            .MaximumLength(200);

        RuleFor(x => x.ActiveBranch)
            .MaximumLength(300);

        RuleFor(x => x.Summary)
            .NotEmpty()
            .MaximumLength(2000);

        RuleFor(x => x.PlannedFiles)
            .Must(files => files is null || files.Count <= 100)
            .WithMessage("PlannedFiles cannot exceed 100 entries.");
    }
}

public class OverlapCheckRequestValidator : AbstractValidator<OverlapCheckRequestDto>
{
    public OverlapCheckRequestValidator()
    {
        RuleFor(x => x.RequesterEmail)
            .NotEmpty()
            .EmailAddress()
            .MaximumLength(320);

        RuleFor(x => x.RepositoryName)
            .NotEmpty()
            .MaximumLength(200);

        RuleFor(x => x.TaskDescription)
            .NotEmpty()
            .MaximumLength(2000);

        RuleFor(x => x.PlannedFiles)
            .Must(files => files is null || files.Count <= 100)
            .WithMessage("PlannedFiles cannot exceed 100 entries.");
    }
}

public class ContextRequestValidator : AbstractValidator<ContextRequestDto>
{
    public ContextRequestValidator()
    {
        RuleFor(x => x.RepositoryName)
            .NotEmpty()
            .MaximumLength(200);

        RuleFor(x => x.Query)
            .NotNull()
            .MaximumLength(1000);

        RuleFor(x => x.MaxItems)
            .InclusiveBetween(1, 50);
    }
}
