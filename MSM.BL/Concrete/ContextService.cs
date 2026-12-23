using System.Text.Json;
using MSM.BL.Helpers;
using MSM.COMMON.Dtos;
using MSM.DAL.Abstract;

using MSM.BL.Abstract;

namespace MSM.BL.Concrete;

public class ContextService(
    IActiveWorkStore activeWorkStore,
    IRepositoryEventRepository eventRepository) : IContextService
{
    public async Task<ContextResponseDto> GetContextAsync(
        ContextRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var maxItems = Math.Clamp(request.MaxItems, 1, 50);
        var queryTokens = PathAndTextHelper.TokenizeWithSynonyms(request.Query);
        var requestedFiles = (request.Files ?? [])
            .Select(PathAndTextHelper.NormalizePath)
            .Where(f => !string.IsNullOrWhiteSpace(f))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var file in requestedFiles)
            queryTokens.UnionWith(PathAndTextHelper.TokenizeWithSynonyms(file));

        var activeWork = await activeWorkStore.GetActiveWorkAsync(
            request.RepositoryName,
            branch: null,
            cancellationToken);

        var relevantActive = activeWork
            .Select(dev => new
            {
                Developer = dev,
                Score = ScoreDeveloperRelevance(dev, queryTokens, requestedFiles)
            })
            .Where(x => x.Score > 0 || queryTokens.Count == 0)
            .OrderByDescending(x => x.Score)
            .ThenByDescending(x => x.Developer.LastHeartbeatUtc)
            .Take(maxItems)
            .Select(x => x.Developer)
            .ToList();

        var recentEvents = await eventRepository.GetRecentByRepositoryAsync(
            request.RepositoryName,
            limit: Math.Max(maxItems * 3, 30),
            cancellationToken);

        var historicalItems = recentEvents
            .Select(ev =>
            {
                var files = ParseFilesJson(ev.ChangedFilesJson);
                var item = new ContextItemDto(
                    ev.EventType.ToString(),
                    ev.Title,
                    ev.Summary,
                    ev.AuthorEmail,
                    ev.SourceBranch,
                    files,
                    ev.OccurredAtUtc,
                    ev.ExternalUrl);

                return new
                {
                    Item = item,
                    Score = ScoreEventRelevance(item, queryTokens, requestedFiles)
                };
            })
            .OrderByDescending(x => x.Score)
            .ThenByDescending(x => x.Item.OccurredAtUtc)
            .Take(maxItems)
            .Select(x => x.Item)
            .ToList();

        return new ContextResponseDto(
            request.RepositoryName,
            request.Query,
            relevantActive,
            historicalItems);
    }

    private static int ScoreDeveloperRelevance(
        DeveloperActivitySummaryDto dev,
        HashSet<string> queryTokens,
        HashSet<string> requestedFiles)
    {
        var score = 0;
        var devFiles = dev.ModifiedFiles.Select(f => f.RelativePath).Concat(dev.PlannedFiles);
        foreach (var f in devFiles)
        {
            if (requestedFiles.Contains(f))
                score += 5;
        }

        var text = string.Join(' ', new[] { dev.ActiveBranch, dev.ClaimedTaskSummary ?? string.Empty }.Concat(devFiles));
        var devTokens = PathAndTextHelper.TokenizeWithSynonyms(text);
        score += devTokens.Intersect(queryTokens, StringComparer.OrdinalIgnoreCase).Count() * 2;
        return score;
    }

    private static int ScoreEventRelevance(
        ContextItemDto item,
        HashSet<string> queryTokens,
        HashSet<string> requestedFiles)
    {
        var score = 0;
        foreach (var f in item.RelatedFiles)
        {
            if (requestedFiles.Contains(PathAndTextHelper.NormalizePath(f)))
                score += 5;
        }

        var text = string.Join(' ', new[] { item.Title, item.Summary, item.Branch ?? string.Empty }.Concat(item.RelatedFiles));
        var itemTokens = PathAndTextHelper.TokenizeWithSynonyms(text);
        score += itemTokens.Intersect(queryTokens, StringComparer.OrdinalIgnoreCase).Count() * 2;
        return score;
    }

    private static List<string> ParseFilesJson(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return [];

        try
        {
            return JsonSerializer.Deserialize<List<string>>(json) ?? [];
        }
        catch
        {
            return [];
        }
    }
}
