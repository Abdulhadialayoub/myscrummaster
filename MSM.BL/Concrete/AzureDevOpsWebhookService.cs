using System.Globalization;
using System.Text.Json;
using MSM.BL.Abstract;
using MSM.BL.Helpers;
using MSM.COMMON.Dtos;
using MSM.COMMON.Enums;
using MSM.DAL.Abstract;
using MSM.DAL.Entities;

namespace MSM.BL.Concrete;

public class AzureDevOpsWebhookService(
    IDeveloperRepository developerRepository,
    IRepositoryEventRepository eventRepository,
    IBrainNotificationPublisher notificationPublisher,
    TimeProvider timeProvider) : IAzureDevOpsWebhookService
{
    public async Task<WebhookAckDto> ProcessAsync(
        JsonElement payload,
        CancellationToken cancellationToken = default)
    {
        var eventType = GetString(payload, "eventType") ?? "unknown";
        if (!payload.TryGetProperty("resource", out var resource) || resource.ValueKind != JsonValueKind.Object)
            return new WebhookAckDto(false, eventType, "Missing resource object in webhook payload.");

        var utcNow = timeProvider.GetUtcNow().UtcDateTime;
        var repoName = GetNestedString(resource, "repository", "name") ?? "unknown-repo";

        return eventType switch
        {
            "git.push" => await HandleGitPushAsync(resource, repoName, eventType, utcNow, cancellationToken),
            "git.pullrequest.created" => await HandlePullRequestAsync(resource, repoName, eventType, DevOpsEventType.PullRequestCreated, utcNow, cancellationToken),
            "git.pullrequest.updated" => await HandlePullRequestAsync(resource, repoName, eventType, DevOpsEventType.PullRequestUpdated, utcNow, cancellationToken),
            _ => new WebhookAckDto(false, eventType, $"Unsupported Azure DevOps eventType '{eventType}'.")
        };
    }

    private async Task<WebhookAckDto> HandleGitPushAsync(
        JsonElement resource,
        string repoName,
        string eventType,
        DateTime utcNow,
        CancellationToken cancellationToken)
    {
        var pushedByEmail = GetNestedString(resource, "pushedBy", "uniqueName");
        var pushedByName = GetNestedString(resource, "pushedBy", "displayName");
        var pushId = GetIntAsString(resource, "pushId");

        if (!string.IsNullOrWhiteSpace(pushId)
            && await eventRepository.ExistsByExternalIdAsync(repoName, DevOpsEventType.GitPush, pushId, cancellationToken))
        {
            return new WebhookAckDto(true, eventType, $"Duplicate push ({pushId}) ignored.");
        }

        string? branch = null;
        if (resource.TryGetProperty("refUpdates", out var refUpdates)
            && refUpdates.ValueKind == JsonValueKind.Array
            && refUpdates.GetArrayLength() > 0)
        {
            branch = StripRefsHeads(GetString(refUpdates[0], "name"));
        }

        var commitMessages = new List<string>();
        if (resource.TryGetProperty("commits", out var commits) && commits.ValueKind == JsonValueKind.Array)
        {
            foreach (var commit in commits.EnumerateArray())
            {
                var comment = GetString(commit, "comment");
                if (!string.IsNullOrWhiteSpace(comment))
                    commitMessages.Add(comment.Trim());

                if (string.IsNullOrWhiteSpace(pushedByEmail))
                    pushedByEmail = GetNestedString(commit, "author", "email");
                if (string.IsNullOrWhiteSpace(pushedByName))
                    pushedByName = GetNestedString(commit, "author", "name");
            }
        }

        var occurredAt = GetDateTime(resource, "date") ?? utcNow;

        if (!string.IsNullOrWhiteSpace(pushedByEmail))
        {
            await developerRepository.UpsertAsync(
                pushedByEmail,
                pushedByName,
                pushedByEmail,
                occurredAt,
                cancellationToken);
        }

        var title = commitMessages.Count > 0
            ? $"Push to {branch ?? "branch"}: {commitMessages[0]}"
            : $"Push to {branch ?? "branch"}";
        var summary = commitMessages.Count > 0
            ? string.Join(" | ", commitMessages.Take(5))
            : $"Push event ({pushId ?? "n/a"}) on {branch ?? "unknown"}";

        var externalUrl = ExtractWebUrl(resource);

        var entity = new RepositoryActivityEventEntity
        {
            Id = Guid.NewGuid(),
            RepositoryName = repoName,
            EventType = DevOpsEventType.GitPush,
            ExternalId = pushId,
            ExternalUrl = externalUrl,
            AuthorEmail = pushedByEmail?.Trim().ToLowerInvariant(),
            AuthorName = pushedByName,
            SourceBranch = branch,
            Title = Truncate(title, 500),
            Summary = Truncate(summary, 4000),
            ChangedFilesJson = "[]",
            OccurredAtUtc = occurredAt,
            CreatedAtUtc = utcNow
        };

        await eventRepository.AddAsync(entity, cancellationToken);
        await notificationPublisher.PublishDevOpsEventAsync(
            new ContextItemDto(
                entity.EventType.ToString(),
                entity.Title,
                entity.Summary,
                entity.AuthorEmail,
                entity.SourceBranch,
                [],
                entity.OccurredAtUtc,
                entity.ExternalUrl),
            repoName,
            cancellationToken);

        return new WebhookAckDto(true, eventType, $"Recorded push on {repoName}/{branch ?? "unknown"}.");
    }

    private async Task<WebhookAckDto> HandlePullRequestAsync(
        JsonElement resource,
        string repoName,
        string eventType,
        DevOpsEventType mappedType,
        DateTime utcNow,
        CancellationToken cancellationToken)
    {
        var prStatus = GetString(resource, "status");
        if (mappedType == DevOpsEventType.PullRequestUpdated
            && string.Equals(prStatus, "completed", StringComparison.OrdinalIgnoreCase))
        {
            mappedType = DevOpsEventType.PullRequestCompleted;
        }

        var prId = GetIntAsString(resource, "pullRequestId");
        if (!string.IsNullOrWhiteSpace(prId)
            && mappedType != DevOpsEventType.PullRequestUpdated
            && await eventRepository.ExistsByExternalIdAsync(repoName, mappedType, prId, cancellationToken))
        {
            return new WebhookAckDto(true, eventType, $"Duplicate PR #{prId} ({mappedType}) ignored.");
        }
        var title = GetString(resource, "title") ?? $"Pull Request #{prId ?? "?"}";
        var description = GetString(resource, "description");
        var sourceBranch = StripRefsHeads(GetString(resource, "sourceRefName"));
        var targetBranch = StripRefsHeads(GetString(resource, "targetRefName"));
        var authorEmail = GetNestedString(resource, "createdBy", "uniqueName");
        var authorName = GetNestedString(resource, "createdBy", "displayName");
        var occurredAt = GetDateTime(resource, "creationDate") ?? utcNow;

        if (!string.IsNullOrWhiteSpace(authorEmail))
        {
            await developerRepository.UpsertAsync(
                authorEmail,
                authorName,
                authorEmail,
                occurredAt,
                cancellationToken);
        }

        var summary = string.IsNullOrWhiteSpace(description)
            ? $"PR #{prId ?? "?"} ({sourceBranch ?? "?"} -> {targetBranch ?? "?"}) [{prStatus ?? "active"}]"
            : description.Trim();

        var externalUrl = ExtractWebUrl(resource);

        var entity = new RepositoryActivityEventEntity
        {
            Id = Guid.NewGuid(),
            RepositoryName = repoName,
            EventType = mappedType,
            ExternalId = prId,
            ExternalUrl = externalUrl,
            AuthorEmail = authorEmail?.Trim().ToLowerInvariant(),
            AuthorName = authorName,
            SourceBranch = sourceBranch,
            TargetBranch = targetBranch,
            Title = Truncate($"PR #{prId ?? "?"}: {title}", 500),
            Summary = Truncate(summary, 4000),
            ChangedFilesJson = "[]",
            OccurredAtUtc = occurredAt,
            CreatedAtUtc = utcNow
        };

        await eventRepository.AddAsync(entity, cancellationToken);
        await notificationPublisher.PublishDevOpsEventAsync(
            new ContextItemDto(
                entity.EventType.ToString(),
                entity.Title,
                entity.Summary,
                entity.AuthorEmail,
                entity.SourceBranch,
                [],
                entity.OccurredAtUtc,
                entity.ExternalUrl),
            repoName,
            cancellationToken);

        return new WebhookAckDto(true, eventType, $"Recorded PR #{prId ?? "?"} ({mappedType}).");
    }

    private static string? StripRefsHeads(string? refName)
    {
        if (string.IsNullOrWhiteSpace(refName))
            return null;

        const string prefix = "refs/heads/";
        return refName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
            ? refName[prefix.Length..]
            : refName;
    }

    private static string? GetString(JsonElement element, string propertyName)
    {
        if (element.TryGetProperty(propertyName, out var prop) && prop.ValueKind == JsonValueKind.String)
            return prop.GetString();
        return null;
    }

    private static string? GetNestedString(JsonElement element, string parentName, string childName)
    {
        if (element.TryGetProperty(parentName, out var parent) && parent.ValueKind == JsonValueKind.Object)
            return GetString(parent, childName);
        return null;
    }

    private static string? GetIntAsString(JsonElement element, string propertyName)
    {
        if (!element.TryGetProperty(propertyName, out var prop))
            return null;

        return prop.ValueKind switch
        {
            JsonValueKind.Number => prop.GetRawText(),
            JsonValueKind.String => prop.GetString(),
            _ => null
        };
    }

    private static DateTime? GetDateTime(JsonElement element, string propertyName)
    {
        var raw = GetString(element, propertyName);
        return DateTimeOffset.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var dto)
            ? dto.UtcDateTime
            : null;
    }

    private static string Truncate(string value, int maxLength)
        => value.Length <= maxLength ? value : value[..maxLength];

    private static string? ExtractWebUrl(JsonElement resource)
    {
        if (resource.TryGetProperty("_links", out var links)
            && links.ValueKind == JsonValueKind.Object
            && links.TryGetProperty("web", out var web)
            && web.ValueKind == JsonValueKind.Object)
        {
            var href = GetString(web, "href");
            if (PathAndTextHelper.IsSafeHttpUrl(href))
                return href!.Trim();
        }

        var remoteUrl = GetString(resource, "remoteUrl");
        return PathAndTextHelper.IsSafeHttpUrl(remoteUrl) ? remoteUrl!.Trim() : null;
    }
}
