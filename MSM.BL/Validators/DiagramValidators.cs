using System.Text.RegularExpressions;
using FluentValidation;
using MSM.COMMON.Dtos;
using MSM.COMMON.Enums;

namespace MSM.BL.Validators;

public partial class SaveDiagramRequestValidator : AbstractValidator<SaveDiagramRequestDto>
{
    /// <summary>The Mermaid keyword that a diagram of each kind starts with.</summary>
    private static readonly Dictionary<DiagramKind, string> Keywords = new()
    {
        [DiagramKind.UseCase] = "usecase-beta",
        [DiagramKind.Sequence] = "sequenceDiagram",
        [DiagramKind.Flow] = "flowchart",
        [DiagramKind.Data] = "erDiagram",
        [DiagramKind.State] = "stateDiagram-v2"
    };

    public SaveDiagramRequestValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(120);
        RuleFor(x => x.Kind).IsInEnum();
        RuleFor(x => x.Source)
            .NotEmpty()
            .MaximumLength(10000)
            .Must((request, source) => Keywords.TryGetValue(request.Kind, out var keyword) && StartsWithKeyword(source, keyword))
            .WithMessage(request => $"A {request.Kind} diagram is Mermaid text that starts with '{Keywords.GetValueOrDefault(request.Kind)}'.")
            // Every teammate's browser draws this text, so it must not load anything from another address or change the settings.
            .Must(source => source is null || !ForbiddenText().IsMatch(source))
            .WithMessage("Diagrams cannot contain links, images, or %%{init} settings.");
    }

    [GeneratedRegex("""//|%%\{|url\(|@import|<img|\bimg["']?\s*:""", RegexOptions.IgnoreCase)]
    private static partial Regex ForbiddenText();

    private static bool StartsWithKeyword(string? source, string keyword)
    {
        var text = source?.TrimStart() ?? string.Empty;
        return text.StartsWith(keyword, StringComparison.Ordinal)
            && (text.Length == keyword.Length || char.IsWhiteSpace(text[keyword.Length]));
    }
}
