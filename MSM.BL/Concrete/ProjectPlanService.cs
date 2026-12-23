using System.Text.Json;
using System.Text.RegularExpressions;
using MSM.BL.Helpers;
using MSM.COMMON.Dtos;
using MSM.COMMON.Enums;
using MSM.COMMON.Errors;
using MSM.COMMON.Results;
using MSM.DAL.Abstract;
using MSM.DAL.Entities;

using MSM.BL.Abstract;

namespace MSM.BL.Concrete;

public partial class ProjectPlanService(
    IProjectPlanRepository planRepository,
    IProjectRepository projectRepository,
    IDeveloperRepository developerRepository,
    IBrainNotificationPublisher notificationPublisher,
    TimeProvider timeProvider) : IProjectPlanService
{
    public async Task<ServiceResult<List<PlanItemDto>>> GetPlanByProjectAsync(
        Guid projectId,
        Guid requesterDeveloperId,
        string requesterEmail,
        bool isGlobalAdmin,
        CancellationToken cancellationToken = default)
    {
        var access = await EnsureProjectAccessAsync(projectId, requesterDeveloperId, requesterEmail, isGlobalAdmin, cancellationToken);
        if (!access.IsSuccess)
            return ServiceResult<List<PlanItemDto>>.Fail(access.Error!.ErrorCode, access.Error.StatusCode, access.Error.Message);

        var items = await planRepository.GetByProjectAsync(projectId, cancellationToken);
        return ServiceResult<List<PlanItemDto>>.Ok(items.Select(ToDto).ToList());
    }

    public async Task<List<PlanItemDto>> GetPlanByRepositoryAsync(
        string repositoryName,
        CancellationToken cancellationToken = default)
    {
        var items = await planRepository.GetByRepositoryAsync(repositoryName, cancellationToken);
        return items.Select(ToDto).ToList();
    }

    public async Task<ServiceResult<PlanItemDto>> CreateItemAsync(
        Guid projectId,
        Guid requesterDeveloperId,
        string requesterEmail,
        bool isGlobalAdmin,
        CreatePlanItemRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var access = await EnsureProjectAccessAsync(
            projectId, requesterDeveloperId, requesterEmail, isGlobalAdmin, cancellationToken);
        if (!access.IsSuccess)
            return ServiceResult<PlanItemDto>.Fail(access.Error!.ErrorCode, access.Error.StatusCode, access.Error.Message);

        var project = access.Value!;

        var utcNow = timeProvider.GetUtcNow().UtcDateTime;
        string? assigneeEmail = string.IsNullOrWhiteSpace(request.AssigneeEmail)
            ? null
            : request.AssigneeEmail.Trim().ToLowerInvariant();
        string? assigneeName = null;

        if (!string.IsNullOrWhiteSpace(assigneeEmail))
        {
            var dev = await developerRepository.GetByEmailAsync(assigneeEmail, cancellationToken);
            assigneeName = dev?.DisplayName;
        }

        var normalizedFiles = (request.TargetFiles ?? [])
            .Select(PathAndTextHelper.NormalizePath)
            .Where(f => !string.IsNullOrWhiteSpace(f))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var entity = new ProjectPlanItemEntity
        {
            Id = Guid.NewGuid(),
            ProjectId = project.Id,
            RepositoryName = project.RepositoryName,
            Title = request.Title.Trim(),
            Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim(),
            AcceptanceCriteria = string.IsNullOrWhiteSpace(request.AcceptanceCriteria)
                ? null
                : request.AcceptanceCriteria.Trim(),
            Status = PlanItemStatus.Todo,
            Priority = NormalizePriority(request.Priority),
            AssigneeEmail = assigneeEmail,
            AssigneeName = assigneeName,
            LinkedBranch = string.IsNullOrWhiteSpace(request.LinkedBranch) ? null : request.LinkedBranch.Trim(),
            TargetFilesJson = JsonSerializer.Serialize(normalizedFiles),
            CreatedAtUtc = utcNow,
            UpdatedAtUtc = utcNow
        };

        await planRepository.AddAsync(entity, cancellationToken);
        var dto = ToDto(entity);
        await notificationPublisher.PublishPlanItemUpdatedAsync(dto, cancellationToken);
        return ServiceResult<PlanItemDto>.Ok(dto);
    }

    public async Task<ServiceResult<List<PlanItemDto>>> ImportFromMarkdownAsync(
        Guid projectId,
        Guid requesterDeveloperId,
        string requesterEmail,
        bool isGlobalAdmin,
        string markdown,
        CancellationToken cancellationToken = default)
    {
        var access = await EnsureProjectAccessAsync(
            projectId, requesterDeveloperId, requesterEmail, isGlobalAdmin, cancellationToken);
        if (!access.IsSuccess)
            return ServiceResult<List<PlanItemDto>>.Fail(access.Error!.ErrorCode, access.Error.StatusCode, access.Error.Message);

        var project = access.Value!;

        var utcNow = timeProvider.GetUtcNow().UtcDateTime;
        var parsedEntities = new List<ProjectPlanItemEntity>();
        string? currentSection = null;

        using var reader = new StringReader(markdown);
        string? line;
        while ((line = reader.ReadLine()) is not null)
        {
            var trimmed = line.Trim();
            if (string.IsNullOrWhiteSpace(trimmed))
                continue;

            var headingMatch = HeadingLineRegex().Match(trimmed);
            if (headingMatch.Success)
            {
                currentSection = headingMatch.Groups[1].Value.Trim();
                continue;
            }

            var match = ChecklistLineRegex().Match(trimmed);
            if (!match.Success)
                continue;

            var marker = match.Groups[1].Value;
            var status = marker switch
            {
                "x" or "X" => PlanItemStatus.Done,
                "/" or "~" => PlanItemStatus.InProgress,
                _ => PlanItemStatus.Todo
            };

            var rawTitle = match.Groups[2].Value.Trim();
            var priority = "Medium";
            var priorityMatch = PriorityTagRegex().Match(rawTitle);
            if (priorityMatch.Success)
            {
                var captured = priorityMatch.Groups[1].Value.ToLowerInvariant();
                priority = captured switch
                {
                    "critical" => "Critical",
                    "high" => "High",
                    "low" => "Low",
                    _ => "Medium"
                };
                rawTitle = PriorityTagRegex().Replace(rawTitle, " ").Trim();
            }

            var targetFiles = BacktickFileRegex()
                .Matches(rawTitle)
                .Select(m => m.Groups[1].Value.Trim())
                .Where(f => !string.IsNullOrWhiteSpace(f))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            var cleanTitle = CollapseWhitespaceRegex().Replace(rawTitle, " ").Trim();
            if (cleanTitle.Length < 2)
                continue;

            parsedEntities.Add(new ProjectPlanItemEntity
            {
                Id = Guid.NewGuid(),
                ProjectId = project.Id,
                RepositoryName = project.RepositoryName,
                Title = cleanTitle.Length <= 200 ? cleanTitle : cleanTitle[..200],
                Description = string.IsNullOrWhiteSpace(currentSection) ? null : $"Section: {currentSection}",
                Status = status,
                Priority = priority,
                TargetFilesJson = JsonSerializer.Serialize(targetFiles),
                CreatedAtUtc = utcNow,
                UpdatedAtUtc = utcNow
            });
        }

        if (parsedEntities.Count == 0)
            return ServiceResult<List<PlanItemDto>>.Ok([]);

        await planRepository.AddRangeAsync(parsedEntities, cancellationToken);
        var dtos = parsedEntities.Select(ToDto).ToList();
        foreach (var dto in dtos)
            await notificationPublisher.PublishPlanItemUpdatedAsync(dto, cancellationToken);

        return ServiceResult<List<PlanItemDto>>.Ok(dtos);
    }

    public async Task<ServiceResult<PlanItemDto>> UpdateItemAsync(
        Guid? expectedProjectId,
        Guid itemId,
        Guid? requesterDeveloperId,
        string? actorEmail,
        string? actorName,
        bool isGlobalAdmin,
        UpdatePlanItemRequestDto request,
        CancellationToken cancellationToken = default)
    {
        if (expectedProjectId.HasValue)
        {
            var projectAccess = await EnsureProjectAccessAsync(
                expectedProjectId.Value,
                requesterDeveloperId ?? Guid.Empty,
                actorEmail ?? string.Empty,
                isGlobalAdmin,
                cancellationToken);
            if (!projectAccess.IsSuccess)
                return ServiceResult<PlanItemDto>.Fail(projectAccess.Error!.ErrorCode, projectAccess.Error.StatusCode, projectAccess.Error.Message);
        }

        var existing = await planRepository.GetByIdAsync(itemId, cancellationToken);
        if (existing is null || (expectedProjectId.HasValue && existing.ProjectId != expectedProjectId.Value))
            return ServiceResult<PlanItemDto>.NotFound(ApiErrorCodes.PlanItemNotFound, "Plan item not found.");

        if (!expectedProjectId.HasValue && (requesterDeveloperId.HasValue || !string.IsNullOrWhiteSpace(actorEmail)))
        {
            var itemProjectAccess = await EnsureProjectAccessAsync(
                existing.ProjectId,
                requesterDeveloperId ?? Guid.Empty,
                actorEmail ?? string.Empty,
                isGlobalAdmin,
                cancellationToken);
            if (!itemProjectAccess.IsSuccess)
                return ServiceResult<PlanItemDto>.Fail(itemProjectAccess.Error!.ErrorCode, itemProjectAccess.Error.StatusCode, itemProjectAccess.Error.Message);
        }

        if (request.Status.HasValue)
            existing.Status = request.Status.Value;
        if (!string.IsNullOrWhiteSpace(request.Title))
            existing.Title = request.Title.Trim();
        if (request.Description is not null)
            existing.Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();
        if (request.LinkedBranch is not null)
            existing.LinkedBranch = string.IsNullOrWhiteSpace(request.LinkedBranch) ? null : request.LinkedBranch.Trim();
        if (request.LinkedPrUrl is not null)
            existing.LinkedPrUrl = string.IsNullOrWhiteSpace(request.LinkedPrUrl) ? null : request.LinkedPrUrl.Trim();

        if (request.AssigneeEmail is not null)
        {
            var normalizedAssignee = request.AssigneeEmail.Trim().ToLowerInvariant();
            existing.AssigneeEmail = string.IsNullOrWhiteSpace(normalizedAssignee) ? null : normalizedAssignee;
            if (!string.IsNullOrWhiteSpace(normalizedAssignee))
            {
                var dev = await developerRepository.GetByEmailAsync(normalizedAssignee, cancellationToken);
                existing.AssigneeName = dev?.DisplayName;
            }
            else
            {
                existing.AssigneeName = null;
            }
        }
        else if (string.IsNullOrWhiteSpace(existing.AssigneeEmail)
                 && !string.IsNullOrWhiteSpace(actorEmail)
                 && request.Status is PlanItemStatus.InProgress or PlanItemStatus.InReview)
        {
            existing.AssigneeEmail = actorEmail.Trim().ToLowerInvariant();
            existing.AssigneeName = actorName;
        }

        existing.UpdatedAtUtc = timeProvider.GetUtcNow().UtcDateTime;
        var updated = await planRepository.UpdateAsync(existing, cancellationToken);
        if (updated is null)
            return ServiceResult<PlanItemDto>.NotFound(ApiErrorCodes.PlanItemNotFound, "Plan item not found.");

        var dto = ToDto(updated);
        await notificationPublisher.PublishPlanItemUpdatedAsync(dto, cancellationToken);
        return ServiceResult<PlanItemDto>.Ok(dto);
    }

    public async Task<ServiceResult> DeleteItemAsync(
        Guid projectId,
        Guid itemId,
        Guid requesterDeveloperId,
        string requesterEmail,
        bool isGlobalAdmin,
        CancellationToken cancellationToken = default)
    {
        var access = await EnsureProjectAccessAsync(projectId, requesterDeveloperId, requesterEmail, isGlobalAdmin, cancellationToken);
        if (!access.IsSuccess)
            return ServiceResult.Fail(access.Error!.ErrorCode, access.Error.StatusCode, access.Error.Message);

        var item = await planRepository.GetByIdAsync(itemId, cancellationToken);
        if (item is null || item.ProjectId != projectId)
            return ServiceResult.NotFound(ApiErrorCodes.PlanItemNotFound, "Plan item not found.");

        var deleted = await planRepository.DeleteAsync(itemId, cancellationToken);
        return deleted
            ? ServiceResult.Ok()
            : ServiceResult.NotFound(ApiErrorCodes.PlanItemNotFound, "Plan item not found.");
    }

    public async Task EnsureDefaultPlanItemsAsync(
        Guid projectId,
        string repositoryName,
        CancellationToken cancellationToken = default)
    {
        var existing = await planRepository.GetByProjectAsync(projectId, cancellationToken);
        if (existing.Count > 0)
            return;

        var utcNow = timeProvider.GetUtcNow().UtcDateTime;
        var seed = new List<ProjectPlanItemEntity>
        {
            new()
            {
                Id = Guid.NewGuid(),
                ProjectId = projectId,
                RepositoryName = repositoryName,
                Title = "JWT + Refresh Token Rotation",
                Description = "Complete access token renewal and token revocation flow.",
                AcceptanceCriteria = "Refresh tokens must be stored as SHA-256 hashes in the database and return 401 when expired.",
                Status = PlanItemStatus.InProgress,
                Priority = "High",
                AssigneeEmail = "abdulhadi@company.com",
                AssigneeName = "Abdulhadi",
                LinkedBranch = "feature/auth",
                TargetFilesJson = JsonSerializer.Serialize(new[] { "Services/AuthService.cs", "Controllers/AuthController.cs" }),
                CreatedAtUtc = utcNow.AddHours(-3),
                UpdatedAtUtc = utcNow.AddMinutes(-15)
            },
            new()
            {
                Id = Guid.NewGuid(),
                ProjectId = projectId,
                RepositoryName = repositoryName,
                Title = "Payment & Cart Checkout Flow",
                Description = "Add payment provider webhook verification and order confirmation pipeline.",
                AcceptanceCriteria = "Double charging must be prevented using an idempotency key.",
                Status = PlanItemStatus.InReview,
                Priority = "Critical",
                AssigneeEmail = "zeynep@company.com",
                AssigneeName = "Zeynep",
                LinkedBranch = "feature/payment-checkout",
                TargetFilesJson = JsonSerializer.Serialize(new[] { "Services/PaymentService.cs", "Services/OrderService.cs" }),
                CreatedAtUtc = utcNow.AddHours(-5),
                UpdatedAtUtc = utcNow.AddMinutes(-20)
            },
            new()
            {
                Id = Guid.NewGuid(),
                ProjectId = projectId,
                RepositoryName = repositoryName,
                Title = "Order Cancellation & Refund Endpoint",
                Description = "Allow users to cancel orders that have not been shipped yet.",
                AcceptanceCriteria = "Inventory restoration and customer notification must be triggered after cancellation.",
                Status = PlanItemStatus.Todo,
                Priority = "Medium",
                TargetFilesJson = JsonSerializer.Serialize(new[] { "Services/OrderCancellationService.cs" }),
                CreatedAtUtc = utcNow.AddHours(-2),
                UpdatedAtUtc = utcNow.AddHours(-2)
            },
            new()
            {
                Id = Guid.NewGuid(),
                ProjectId = projectId,
                RepositoryName = repositoryName,
                Title = "SignalR Live Team Radar Infrastructure",
                Description = "Repository-scoped SignalR groups and real-time heartbeat broadcasting.",
                Status = PlanItemStatus.Done,
                Priority = "High",
                AssigneeEmail = "admin@msm.local",
                AssigneeName = "MSM Admin",
                LinkedBranch = "main",
                TargetFilesJson = JsonSerializer.Serialize(new[] { "Hubs/ProjectBrainHub.cs" }),
                CreatedAtUtc = utcNow.AddDays(-1),
                UpdatedAtUtc = utcNow.AddHours(-6)
            }
        };

        await planRepository.AddRangeAsync(seed, cancellationToken);
    }

    private async Task<ServiceResult<ProjectEntity>> EnsureProjectAccessAsync(
        Guid projectId,
        Guid requesterDeveloperId,
        string requesterEmail,
        bool isGlobalAdmin,
        CancellationToken cancellationToken)
    {
        var project = await projectRepository.GetByIdAsync(projectId, cancellationToken);
        if (project is null)
            return ServiceResult<ProjectEntity>.NotFound(ApiErrorCodes.ProjectNotFound, "Project not found.");

        if (isGlobalAdmin)
            return ServiceResult<ProjectEntity>.Ok(project);

        var members = await projectRepository.GetMembersAsync(projectId, cancellationToken);
        var normalizedEmail = requesterEmail.Trim().ToLowerInvariant();
        var isMember = members.Any(m =>
            string.Equals(m.Status, "Active", StringComparison.OrdinalIgnoreCase)
            && (m.DeveloperId == requesterDeveloperId
                || string.Equals(m.Email, normalizedEmail, StringComparison.OrdinalIgnoreCase)));

        if (!isMember)
        {
            return ServiceResult<ProjectEntity>.Forbidden(
                ApiErrorCodes.ProjectAccessDenied,
                "You are not a member of this project.");
        }

        return ServiceResult<ProjectEntity>.Ok(project);
    }

    private static string NormalizePriority(string priority)
    {
        if (string.Equals(priority, "Low", StringComparison.OrdinalIgnoreCase)) return "Low";
        if (string.Equals(priority, "High", StringComparison.OrdinalIgnoreCase)) return "High";
        if (string.Equals(priority, "Critical", StringComparison.OrdinalIgnoreCase)) return "Critical";
        return "Medium";
    }

    private static PlanItemDto ToDto(ProjectPlanItemEntity e)
    {
        List<string> files;
        try
        {
            files = JsonSerializer.Deserialize<List<string>>(e.TargetFilesJson) ?? [];
        }
        catch
        {
            files = [];
        }

        return new PlanItemDto(
            e.Id,
            e.ProjectId,
            e.RepositoryName,
            e.Title,
            e.Description,
            e.AcceptanceCriteria,
            e.Status,
            e.Priority,
            e.AssigneeEmail,
            e.AssigneeName,
            e.LinkedBranch,
            e.LinkedPrUrl,
            files,
            e.CreatedAtUtc,
            e.UpdatedAtUtc);
    }

    [GeneratedRegex(@"^[-*]\s*\[([ xX/~])\]\s+(.+)$")]
    private static partial Regex ChecklistLineRegex();

    [GeneratedRegex(@"^#{1,6}\s+(.+)$")]
    private static partial Regex HeadingLineRegex();

    [GeneratedRegex(@"\[(Critical|High|Medium|Low)\]", RegexOptions.IgnoreCase)]
    private static partial Regex PriorityTagRegex();

    [GeneratedRegex(@"`([^`\s]+\.[a-zA-Z0-9]{1,10})`")]
    private static partial Regex BacktickFileRegex();

    [GeneratedRegex(@"\s{2,}")]
    private static partial Regex CollapseWhitespaceRegex();
}
