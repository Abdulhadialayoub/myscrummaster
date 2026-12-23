using System.Text.Json;
using MSM.COMMON.Dtos;
using MSM.DAL.Entities;

namespace MSM.BL.Helpers;

public static class RepositoryEventMapper
{
    public static ContextItemDto ToContextItem(this RepositoryActivityEventEntity ev)
        => new(
            ev.EventType.ToString(),
            ev.Title,
            ev.Summary,
            ev.AuthorEmail,
            ev.SourceBranch,
            ParseFilesJson(ev.ChangedFilesJson),
            ev.OccurredAtUtc,
            ev.ExternalUrl);

    private static List<string> ParseFilesJson(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return [];

        try
        {
            return JsonSerializer.Deserialize<List<string>>(json) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }
}
