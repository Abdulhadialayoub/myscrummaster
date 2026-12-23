using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;
using MSM.BL.Abstract;
using MSM.BL.Helpers;
using MSM.BL.Options;
using MSM.COMMON.Dtos;
using MSM.COMMON.Enums;
using MSM.COMMON.Errors;
using MSM.COMMON.Results;
using MSM.DAL.Abstract;
using MSM.DAL.Entities;

namespace MSM.BL.Concrete;

public class AzureDevOpsSyncService(
    HttpClient httpClient,
    IProjectRepository projectRepository,
    IRepositoryEventRepository eventRepository,
    IDeveloperRepository developerRepository,
    IBrainNotificationPublisher notificationPublisher,
    IOptions<BrainOptions> brainOptions,
    TimeProvider timeProvider) : IAzureDevOpsSyncService
{
    public async Task<ServiceResult<AzureDevOpsSyncResultDto>> SyncProjectAsync(
        Guid projectId,
        Guid requesterDeveloperId,
        string requesterEmail,
        bool isGlobalAdmin,
        CancellationToken cancellationToken = default)
    {
        var project = await projectRepository.GetByIdAsync(projectId, cancellationToken);
        if (project is null)
            return ServiceResult<AzureDevOpsSyncResultDto>.NotFound(ApiErrorCodes.ProjectNotFound, "Project not found.");

        if (!isGlobalAdmin)
        {
            var members = await projectRepository.GetMembersAsync(projectId, cancellationToken);
            var normalizedEmail = requesterEmail.Trim().ToLowerInvariant();
            if (!members.Any(m => string.Equals(m.Status, "Active", StringComparison.OrdinalIgnoreCase)
                                  && (m.DeveloperId == requesterDeveloperId
                                      || string.Equals(m.Email, normalizedEmail, StringComparison.OrdinalIgnoreCase))))
            {
                return ServiceResult<AzureDevOpsSyncResultDto>.Forbidden(
                    ApiErrorCodes.ProjectAccessDenied,
                    "You are not a member of this project.");
            }
        }

        if (string.IsNullOrWhiteSpace(project.AzureDevOpsOrgUrl)
            || string.IsNullOrWhiteSpace(project.AzureDevOpsProject)
            || string.IsNullOrWhiteSpace(project.AzureDevOpsRepository)
            || string.IsNullOrWhiteSpace(project.AzureDevOpsPat))
        {
            return ServiceResult<AzureDevOpsSyncResultDto>.BadRequest(
                ApiErrorCodes.DevOpsNotConfigured,
                "Azure DevOps connection is not fully configured for this project (Org URL, Project, Repo, and PAT are required).");
        }

        var orgUrl = project.AzureDevOpsOrgUrl.TrimEnd('/');
        if (!await IsAllowedExternalHostAsync(orgUrl, cancellationToken))
        {
            return ServiceResult<AzureDevOpsSyncResultDto>.BadRequest(
                ApiErrorCodes.DevOpsSyncFailed,
                "Azure DevOps OrganizationUrl must resolve to a public HTTPS host.");
        }

        var azProject = Uri.EscapeDataString(project.AzureDevOpsProject.Trim());
        var azRepo = Uri.EscapeDataString(project.AzureDevOpsRepository.Trim());
        var utcNow = timeProvider.GetUtcNow().UtcDateTime;

        var rawPat = ResolvePat(project.AzureDevOpsPat);
        if (string.IsNullOrWhiteSpace(rawPat))
        {
            return ServiceResult<AzureDevOpsSyncResultDto>.BadRequest(
                ApiErrorCodes.DevOpsNotConfigured,
                "Stored Azure DevOps PAT could not be decrypted. Please save it again.");
        }

        var basicToken = Convert.ToBase64String(Encoding.ASCII.GetBytes($":{rawPat}"));
        httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic", basicToken);
        httpClient.DefaultRequestHeaders.Accept.Clear();
        httpClient.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        var commitsResult = await SyncCommitsAsync(orgUrl, azProject, azRepo, project.RepositoryName, utcNow, cancellationToken);
        if (!commitsResult.IsSuccess)
            return ServiceResult<AzureDevOpsSyncResultDto>.Fail(commitsResult.Error!.ErrorCode, commitsResult.Error.StatusCode, commitsResult.Error.Message);

        var prsResult = await SyncPullRequestsAsync(orgUrl, azProject, azRepo, project.RepositoryName, utcNow, cancellationToken);
        if (!prsResult.IsSuccess)
            return ServiceResult<AzureDevOpsSyncResultDto>.Fail(prsResult.Error!.ErrorCode, prsResult.Error.StatusCode, prsResult.Error.Message);

        var commitsImported = commitsResult.Value;
        var prsImported = prsResult.Value;

        await projectRepository.UpdateAzureDevOpsConfigAsync(
            project.Id,
            orgUrl: null,
            azProject: null,
            azRepo: null,
            pat: null,
            lastSyncedAtUtc: utcNow,
            cancellationToken);

        return ServiceResult<AzureDevOpsSyncResultDto>.Ok(new AzureDevOpsSyncResultDto(
            commitsImported,
            prsImported,
            utcNow,
            $"Synced {commitsImported} new commit(s) and {prsImported} new pull request(s) from Azure DevOps."));
    }

    private async Task<ServiceResult<int>> SyncCommitsAsync(
        string orgUrl,
        string azProject,
        string azRepo,
        string msmRepoName,
        DateTime utcNow,
        CancellationToken cancellationToken)
    {
        var url = $"{orgUrl}/{azProject}/_apis/git/repositories/{azRepo}/commits?$top=15&api-version=7.1";
        using var response = await httpClient.GetAsync(url, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return ServiceResult<int>.Fail(
                ApiErrorCodes.DevOpsSyncFailed,
                502,
                $"Azure DevOps commits API returned HTTP {(int)response.StatusCode}.");
        }

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
        if (!doc.RootElement.TryGetProperty("value", out var value) || value.ValueKind != JsonValueKind.Array)
            return ServiceResult<int>.Ok(0);

        var imported = 0;
        foreach (var item in value.EnumerateArray())
        {
            var commitId = GetString(item, "commitId");
            if (string.IsNullOrWhiteSpace(commitId))
                continue;

            if (await eventRepository.ExistsByExternalIdAsync(msmRepoName, DevOpsEventType.GitPush, commitId, cancellationToken))
                continue;

            var comment = GetString(item, "comment") ?? "Commit";
            var authorEmail = GetNestedString(item, "author", "email");
            var authorName = GetNestedString(item, "author", "name");
            var occurredAt = GetNestedDateTime(item, "author", "date") ?? utcNow;
            var remoteUrl = GetString(item, "remoteUrl");

            if (!string.IsNullOrWhiteSpace(authorEmail))
                await developerRepository.UpsertAsync(authorEmail, authorName, authorEmail, occurredAt, cancellationToken);

            var shortSha = commitId.Length >= 8 ? commitId[..8] : commitId;
            var firstLine = comment.Split('\n', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()?.Trim() ?? comment;

            var entity = new RepositoryActivityEventEntity
            {
                Id = Guid.NewGuid(),
                RepositoryName = msmRepoName,
                EventType = DevOpsEventType.GitPush,
                ExternalId = commitId,
                ExternalUrl = remoteUrl,
                AuthorEmail = authorEmail?.Trim().ToLowerInvariant(),
                AuthorName = authorName,
                Title = $"Commit {shortSha}: {Truncate(firstLine, 400)}",
                Summary = Truncate(comment.Trim(), 4000),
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
                msmRepoName,
                cancellationToken);
            imported++;
        }

        return ServiceResult<int>.Ok(imported);
    }

    private async Task<ServiceResult<int>> SyncPullRequestsAsync(
        string orgUrl,
        string azProject,
        string azRepo,
        string msmRepoName,
        DateTime utcNow,
        CancellationToken cancellationToken)
    {
        var url = $"{orgUrl}/{azProject}/_apis/git/repositories/{azRepo}/pullrequests?searchCriteria.status=all&$top=15&api-version=7.1";
        using var response = await httpClient.GetAsync(url, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return ServiceResult<int>.Fail(
                ApiErrorCodes.DevOpsSyncFailed,
                502,
                $"Azure DevOps pullrequests API returned HTTP {(int)response.StatusCode}.");
        }

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
        if (!doc.RootElement.TryGetProperty("value", out var value) || value.ValueKind != JsonValueKind.Array)
            return ServiceResult<int>.Ok(0);

        var imported = 0;
        foreach (var pr in value.EnumerateArray())
        {
            var prId = pr.TryGetProperty("pullRequestId", out var idProp) ? idProp.GetRawText() : null;
            if (string.IsNullOrWhiteSpace(prId))
                continue;

            var status = GetString(pr, "status");
            var eventType = string.Equals(status, "completed", StringComparison.OrdinalIgnoreCase)
                ? DevOpsEventType.PullRequestCompleted
                : DevOpsEventType.PullRequestCreated;

            if (await eventRepository.ExistsByExternalIdAsync(msmRepoName, eventType, prId, cancellationToken))
                continue;

            var title = GetString(pr, "title") ?? $"Pull Request #{prId}";
            var description = GetString(pr, "description");
            var sourceBranch = StripRefsHeads(GetString(pr, "sourceRefName"));
            var targetBranch = StripRefsHeads(GetString(pr, "targetRefName"));
            var authorEmail = GetNestedString(pr, "createdBy", "uniqueName");
            var authorName = GetNestedString(pr, "createdBy", "displayName");
            var occurredAt = GetDateTime(pr, "creationDate") ?? utcNow;
            var webUrl = $"{orgUrl}/{azProject}/_git/{azRepo}/pullrequest/{prId}";

            if (!string.IsNullOrWhiteSpace(authorEmail))
                await developerRepository.UpsertAsync(authorEmail, authorName, authorEmail, occurredAt, cancellationToken);

            var entity = new RepositoryActivityEventEntity
            {
                Id = Guid.NewGuid(),
                RepositoryName = msmRepoName,
                EventType = eventType,
                ExternalId = prId,
                ExternalUrl = webUrl,
                AuthorEmail = authorEmail?.Trim().ToLowerInvariant(),
                AuthorName = authorName,
                SourceBranch = sourceBranch,
                TargetBranch = targetBranch,
                Title = Truncate($"PR #{prId}: {title}", 500),
                Summary = string.IsNullOrWhiteSpace(description)
                    ? $"PR #{prId} ({sourceBranch ?? "?"} -> {targetBranch ?? "?"}) [{status ?? "active"}]"
                    : Truncate(description.Trim(), 4000),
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
                msmRepoName,
                cancellationToken);
            imported++;
        }

        return ServiceResult<int>.Ok(imported);
    }

    private static string? StripRefsHeads(string? refName)
    {
        if (string.IsNullOrWhiteSpace(refName)) return null;
        const string prefix = "refs/heads/";
        return refName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
            ? refName[prefix.Length..]
            : refName;
    }

    private static string? GetString(JsonElement el, string prop)
        => el.TryGetProperty(prop, out var val) && val.ValueKind == JsonValueKind.String ? val.GetString() : null;

    private static string? GetNestedString(JsonElement el, string parent, string child)
        => el.TryGetProperty(parent, out var p) && p.ValueKind == JsonValueKind.Object ? GetString(p, child) : null;

    private static DateTime? GetDateTime(JsonElement el, string prop)
        => DateTime.TryParse(GetString(el, prop), out var dt) ? dt.ToUniversalTime() : null;

    private static DateTime? GetNestedDateTime(JsonElement el, string parent, string child)
        => DateTime.TryParse(GetNestedString(el, parent, child), out var dt) ? dt.ToUniversalTime() : null;

    private string? ResolvePat(string storedPat)
    {
        if (!storedPat.StartsWith("v1:", StringComparison.Ordinal))
            return storedPat;

        var key = brainOptions.Value.GetSecretEncryptionKey();
        if (TotpHelper.TryUnprotectSecret(storedPat, key, out var decrypted))
            return decrypted;

        // Fallback to JwtSigningKey if DataProtectionKey was rotated after PAT storage
        if (!string.Equals(key, brainOptions.Value.JwtSigningKey, StringComparison.Ordinal)
            && TotpHelper.TryUnprotectSecret(storedPat, brainOptions.Value.JwtSigningKey, out decrypted))
        {
            return decrypted;
        }

        return null;
    }

    private static async Task<bool> IsAllowedExternalHostAsync(string orgUrl, CancellationToken cancellationToken)
    {
        if (!PathAndTextHelper.IsSafeExternalHttpsUrl(orgUrl))
            return false;

        var uri = new Uri(orgUrl);
        if (IPAddress.TryParse(uri.DnsSafeHost, out var literalIp))
            return !PathAndTextHelper.IsDisallowedIpAddress(literalIp);

        try
        {
            var addresses = await Dns.GetHostAddressesAsync(uri.DnsSafeHost, cancellationToken);
            return addresses.Length > 0 && addresses.All(ip => !PathAndTextHelper.IsDisallowedIpAddress(ip));
        }
        catch
        {
            return false;
        }
    }

    private static string Truncate(string value, int maxLen)
        => value.Length <= maxLen ? value : value[..maxLen];
}
