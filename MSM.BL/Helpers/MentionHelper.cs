using MSM.COMMON.Dtos;
using MSM.DAL.Entities;

namespace MSM.BL.Helpers;

public static class MentionHelper
{
    /// <summary>Finds "@Full Name" and "@email" of active members. Two members with one name are both mentioned; their emails tell them apart.</summary>
    public static List<MessageMentionDto> FindMentions(string text, IReadOnlyCollection<ProjectMemberEntity> members)
    {
        // The longest label first, so "@Ann Dev" is not read as "@Ann".
        var labels = members
            .Where(m => string.Equals(m.Status, "Active", StringComparison.OrdinalIgnoreCase))
            .SelectMany(m => new[] { (Label: m.DisplayName?.Trim(), m.Email), (Label: m.Email, m.Email) })
            .Where(l => !string.IsNullOrEmpty(l.Label))
            .GroupBy(l => l.Label!, l => l.Email, StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(g => g.Key.Length)
            .ToList();

        var mentions = new List<MessageMentionDto>();
        for (var at = text.IndexOf('@'); at >= 0; at = text.IndexOf('@', at + 1))
        {
            // The @ inside an email address is not a mention.
            if (at > 0 && char.IsLetterOrDigit(text[at - 1]))
                continue;

            var match = labels.Find(l =>
                string.Compare(text, at + 1, l.Key, 0, l.Key.Length, StringComparison.OrdinalIgnoreCase) == 0
                && (at + 1 + l.Key.Length >= text.Length || !char.IsLetterOrDigit(text[at + 1 + l.Key.Length])));
            if (match is null)
                continue;

            mentions.Add(new MessageMentionDto(at, match.Key.Length + 1, [.. match.Distinct(StringComparer.OrdinalIgnoreCase)]));
            at += match.Key.Length;
        }
        return mentions;
    }
}
