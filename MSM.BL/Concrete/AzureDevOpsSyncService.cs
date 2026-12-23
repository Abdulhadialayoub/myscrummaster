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
using static MSM.BL.Helpers.AzureDevOpsJsonHelper;
using static MSM.BL.Helpers.PathAndTextHelper;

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
            if (members.FindActiveMember(requesterDeveloperId, requesterEmail) is null)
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
        var fetched = await FetchItemsAsync(url, "commits", cancellationToken);
        if (!fetched.IsSuccess)
            return ServiceResult<int>.Fail(fetched.Error!.ErrorCode, fetched.Error.StatusCode, fetched.Error.Message);

        var imported = 0;
        foreach (var item in fetched.Value!)
        {
            var commitId = GetString(item, "commitId");
            if (string.IsNullOrWhiteSpace(commitId))
                continue;

            if (await eventRepository.ExistsByExternalIdAsync(msmRepoName, DevOpsEventType.GitPush, commitId, cancellationToken))
                continue;

            var comment = GetString(item, "comment") ?? "Commit";
            var authorEmail = GetNestedString(item, "author", "email");
            var authorName = GetNestedString(item, "author", "name");
            var occurredAt = ParseUtc(GetNestedString(item, "author", "date")) ?? utcNow;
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
            await notificationPublisher.PublishDevOpsEventAsync(entity.ToContextItem(), msmRepoName, cancellationToken);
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
        var fetched = await FetchItemsAsync(url, "pullrequests", cancellationToken);
        if (!fetched.IsSuccess)
            return ServiceResult<int>.Fail(fetched.Error!.ErrorCode, fetched.Error.StatusCode, fetched.Error.Message);

        var imported = 0;
        foreach (var pr in fetched.Value!)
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
            var occurredAt = ParseUtc(GetString(pr, "creationDate")) ?? utcNow;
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
            await notificationPublisher.PublishDevOpsEventAsync(entity.ToContextItem(), msmRepoName, cancellationToken);
            imported++;
        }

        return ServiceResult<int>.Ok(imported);
    }

    private async Task<ServiceResult<List<JsonElement>>> FetchItemsAsync(
        string url,
        string resourceName,
        CancellationToken cancellationToken)
    {
        using var response = await httpClient.GetAsync(url, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return ServiceResult<List<JsonElement>>.Fail(
                ApiErrorCodes.DevOpsSyncFailed,
                502,
                $"Azure DevOps {resourceName} API returned HTTP {(int)response.StatusCode}.");
        }

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
        return ServiceResult<List<JsonElement>>.Ok(
            doc.RootElement.TryGetProperty("value", out var value) && value.ValueKind == JsonValueKind.Array
                ? value.EnumerateArray().Select(item => item.Clone()).ToList()
                : []);
    }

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
        if (!IsSafeExternalHttpsUrl(orgUrl))
            return false;

        var uri = new Uri(orgUrl);
        if (IPAddress.TryParse(uri.DnsSafeHost, out var literalIp))
            return !IsDisallowedIpAddress(literalIp);

        try
        {
            var addresses = await Dns.GetHostAddressesAsync(uri.DnsSafeHost, cancellationToken);
            return addresses.Length > 0 && addresses.All(ip => !IsDisallowedIpAddress(ip));
        }
        catch
        {
            return false;
        }
    }
}
