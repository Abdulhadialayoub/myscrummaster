using MSM.BL.Helpers;
using MSM.COMMON.Dtos;
using MSM.COMMON.Enums;

using MSM.BL.Abstract;

namespace MSM.BL.Concrete;

public class OverlapEngine(IActiveWorkStore activeWorkStore) : IOverlapEngine
{
    public async Task<OverlapCheckResponseDto> CheckOverlapAsync(
        OverlapCheckRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var teamActivity = await activeWorkStore.GetActiveWorkAsync(
            request.RepositoryName,
            branch: null,
            cancellationToken);

        var requesterEmail = request.RequesterEmail.Trim();
        var plannedFiles = (request.PlannedFiles ?? [])
            .Select(PathAndTextHelper.NormalizePath)
            .Where(f => !string.IsNullOrWhiteSpace(f))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var plannedStems = plannedFiles
            .Select(PathAndTextHelper.GetStem)
            .Where(s => s.Length >= 3)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var plannedFolders = plannedFiles
            .Select(PathAndTextHelper.GetFolderPath)
            .Where(f => !string.IsNullOrWhiteSpace(f))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var queryTokens = PathAndTextHelper.TokenizeWithSynonyms(request.TaskDescription);
        foreach (var file in plannedFiles)
            queryTokens.UnionWith(PathAndTextHelper.TokenizeWithSynonyms(file));

        var matches = new List<OverlapMatchDto>();

        foreach (var dev in teamActivity)
        {
            if (string.Equals(dev.DeveloperEmail, requesterEmail, StringComparison.OrdinalIgnoreCase))
            {
                matches.AddRange(FindOwnAgents(dev, request, plannedFiles));
                continue;
            }

            var match = EvaluateDeveloper(dev, plannedFiles, plannedStems, plannedFolders, queryTokens);
            if (match is not null)
                matches.Add(match);
        }

        matches = matches
            .OrderByDescending(m => m.Severity)
            .ThenByDescending(m => m.ConfidenceScore)
            .ThenByDescending(m => m.LastActivityUtc)
            .ToList();

        var overallStatus = matches.Count > 0 ? matches[0].Severity : OverlapStatus.Clear;
        var hasOverlap = overallStatus != OverlapStatus.Clear;
        var recommendation = BuildRecommendation(matches);

        return new OverlapCheckResponseDto(hasOverlap, overallStatus, matches, recommendation);
    }

    /// <summary>
    /// Other agents of the same person on the same task or files. Compares announced files only:
    /// agents in one folder all report the same modified files.
    /// </summary>
    private static IEnumerable<OverlapMatchDto> FindOwnAgents(
        DeveloperActivitySummaryDto dev, OverlapCheckRequestDto request, List<string> plannedFiles)
    {
        if (request.AgentId is null)
            yield break;

        foreach (var agent in (dev.Agents ?? []).Where(a => a.Id != request.AgentId))
        {
            var files = plannedFiles.Intersect(agent.Files, StringComparer.OrdinalIgnoreCase).ToList();
            if (files.Count == 0 && !agent.Tasks.Contains(request.TaskDescription, StringComparer.OrdinalIgnoreCase))
                continue;

            yield return new OverlapMatchDto(
                dev.DeveloperEmail, dev.DeveloperName, dev.ActiveBranch, ActivityStatus.Active, OverlapStatus.DirectConflict,
                0.95, files, string.Join(", ", agent.Tasks), dev.LastHeartbeatUtc, agent.Name);
        }
    }

    private static OverlapMatchDto? EvaluateDeveloper(
        DeveloperActivitySummaryDto dev,
        List<string> plannedFiles,
        HashSet<string> plannedStems,
        HashSet<string> plannedFolders,
        HashSet<string> queryTokens)
    {
        var devFiles = dev.ModifiedFiles
            .Select(f => PathAndTextHelper.NormalizePath(f.RelativePath))
            .Concat(dev.PlannedFiles.Select(PathAndTextHelper.NormalizePath))
            .Where(f => !string.IsNullOrWhiteSpace(f))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var matchedFiles = new List<string>();
        var score = 0.0;
        var severity = OverlapStatus.Clear;

        // 1. Direct file overlap
        foreach (var planned in plannedFiles)
        {
            if (devFiles.Contains(planned, StringComparer.OrdinalIgnoreCase))
                matchedFiles.Add(planned);
        }

        if (matchedFiles.Count > 0)
        {
            severity = OverlapStatus.DirectConflict;
            score = 0.95;
        }
        else
        {
            // 2. Stem or folder module overlap
            foreach (var devFile in devFiles)
            {
                var devStem = PathAndTextHelper.GetStem(devFile);
                var devFolder = PathAndTextHelper.GetFolderPath(devFile);

                if (plannedStems.Contains(devStem)
                    || (!string.IsNullOrWhiteSpace(devFolder) && plannedFolders.Contains(devFolder)))
                {
                    matchedFiles.Add(devFile);
                }
            }

            if (matchedFiles.Count > 0)
            {
                severity = OverlapStatus.InProgress;
                score = 0.75;
            }
        }

        // 3. Token & domain synonym overlap (intent matching)
        var targetText = string.Join(
            ' ',
            new[] { dev.ActiveBranch, dev.ClaimedTaskSummary ?? string.Empty }
                .Concat(devFiles));
        var targetTokens = PathAndTextHelper.TokenizeWithSynonyms(targetText);

        var sharedTokens = queryTokens.Intersect(targetTokens, StringComparer.OrdinalIgnoreCase).ToList();
        if (sharedTokens.Count > 0)
        {
            var sharedGroups = sharedTokens.Count(t => t.StartsWith("group:", StringComparison.Ordinal));
            var sharedRaw = sharedTokens.Count - sharedGroups;

            double semanticScore;
            if (sharedGroups >= 1 && (sharedRaw >= 1 || sharedGroups >= 2 || devFiles.Count > 0))
            {
                semanticScore = Math.Min(0.88, 0.70 + (sharedGroups - 1) * 0.08 + sharedRaw * 0.04);
            }
            else if (sharedRaw >= 2)
            {
                var denom = Math.Max(1, Math.Min(queryTokens.Count, targetTokens.Count));
                semanticScore = Math.Min(0.85, 0.45 + (double)sharedRaw / denom * 0.40);
            }
            else
            {
                semanticScore = 0.40;
            }

            if (semanticScore > score)
            {
                score = Math.Round(semanticScore, 2);
                severity = score >= 0.65 ? OverlapStatus.InProgress : OverlapStatus.Related;
            }

            // Include relevant files from dev when semantic overlap triggered without direct file matches
            if (matchedFiles.Count == 0 && devFiles.Count > 0)
            {
                foreach (var devFile in devFiles)
                {
                    var fileTokens = PathAndTextHelper.TokenizeWithSynonyms(devFile);
                    if (fileTokens.Overlaps(queryTokens))
                        matchedFiles.Add(devFile);
                }

                if (matchedFiles.Count == 0)
                    matchedFiles.AddRange(devFiles.Take(5));
            }
        }

        if (severity == OverlapStatus.Clear)
            return null;

        // Downgrade stale activity so it warns softly without blocking
        if (dev.Status == ActivityStatus.Stale && severity > OverlapStatus.Related)
        {
            severity = OverlapStatus.Related;
            score = Math.Min(score, 0.50);
        }

        return new OverlapMatchDto(
            dev.DeveloperEmail,
            dev.DeveloperName,
            dev.ActiveBranch,
            dev.Status,
            severity,
            Math.Round(score, 2),
            matchedFiles.Distinct(StringComparer.OrdinalIgnoreCase).ToList(),
            dev.ClaimedTaskSummary,
            dev.LastHeartbeatUtc);
    }

    private static string BuildRecommendation(List<OverlapMatchDto> matches)
    {
        if (matches.Count == 0)
            return "No active or conflicting team work found. Safe to proceed.";

        var top = matches[0];
        if (top.OwnAgentName is not null)
        {
            var shared = top.MatchedFiles.Count == 0 ? "the same task" : $"the same files ({string.Join(", ", top.MatchedFiles)})";
            return $"WARNING: Another agent of the same developer, {top.OwnAgentName}, is working on {shared}: \"{top.ActiveTaskSummary}\". Wait until it finishes, or choose another task.";
        }

        var devLabel = string.IsNullOrWhiteSpace(top.DeveloperName)
            ? top.DeveloperEmail
            : $"{top.DeveloperName} ({top.DeveloperEmail})";

        if (top.ActivityStatus == ActivityStatus.Stale)
        {
            return $"{devLabel} previously worked on related files in branch '{top.Branch}', but the session is currently stale. Check the latest status before taking over.";
        }

        if (top.Severity == OverlapStatus.DirectConflict)
        {
            return $"WARNING: {devLabel} is actively working on the same files in branch '{top.Branch}' ({string.Join(", ", top.MatchedFiles)}). Sync with the existing work instead of writing from scratch.";
        }

        if (top.Severity == OverlapStatus.InProgress)
        {
            return $"{devLabel} is currently working on a related module in branch '{top.Branch}'. Build on the existing implementation or coordinate with the developer to avoid duplicate work.";
        }

        return $"{devLabel} is working in a related area on branch '{top.Branch}'. Check existing interfaces for consistency.";
    }
}
