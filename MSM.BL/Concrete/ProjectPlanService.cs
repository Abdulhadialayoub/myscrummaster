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
    ITeamNotificationPublisher notificationPublisher,
    TimeProvider timeProvider) : IProjectPlanService
{
    public async Task<ServiceResult<List<PlanItemDto>>> GetPlanByProjectAsync(
        Guid projectId,
        Guid requesterDeveloperId,
        string requesterEmail,
        bool isGlobalAdmin,
        CancellationToken cancellationToken = default)
    {
        var access = await projectRepository.EnsureAccessAsync(projectId, requesterDeveloperId, requesterEmail, isGlobalAdmin, cancellationToken);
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
        var access = await projectRepository.EnsureAccessAsync(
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
            if (!await IsProjectMemberAsync(project.Id, assigneeEmail, cancellationToken))
                return AssigneeNotMember();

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
            Milestone = string.IsNullOrWhiteSpace(request.Milestone) ? null : request.Milestone.Trim(),
            Section = string.IsNullOrWhiteSpace(request.Section) ? null : request.Section.Trim(),
            Status = PlanItemStatus.Todo,
            Priority = NormalizePriority(request.Priority),
            AssigneeEmail = assigneeEmail,
            AssigneeName = assigneeName,
            LinkedBranch = string.IsNullOrWhiteSpace(request.LinkedBranch) ? null : request.LinkedBranch.Trim(),
            TargetFilesJson = JsonSerializer.Serialize(normalizedFiles),
            CreatedAtUtc = utcNow,
            UpdatedAtUtc = utcNow,
            UpdatedByEmail = requesterEmail
        };

        await planRepository.AddAsync(entity, cancellationToken);
        var dto = ToDto(entity);
        await notificationPublisher.PublishPlanItemUpdatedAsync(dto, cancellationToken);
        await NotifyAssigneeAsync(dto, previousAssignee: null, cancellationToken);
        return ServiceResult<PlanItemDto>.Ok(dto);
    }

    private async Task<bool> IsProjectMemberAsync(Guid projectId, string email, CancellationToken cancellationToken)
        => (await projectRepository.GetMembersAsync(projectId, cancellationToken))
            .Any(m => string.Equals(m.Email, email, StringComparison.OrdinalIgnoreCase));

    /// <summary>Tells a person that someone else gave them this task.</summary>
    private async Task NotifyAssigneeAsync(PlanItemDto item, string? previousAssignee, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(item.AssigneeEmail)
            || IsSame(item.AssigneeEmail, previousAssignee)
            || IsSame(item.AssigneeEmail, item.UpdatedByEmail)
            || await developerRepository.GetByEmailAsync(item.AssigneeEmail, cancellationToken) is not { } assignee
            // An invited person cannot see the project until they join.
            || (await projectRepository.GetMembersAsync(item.ProjectId, cancellationToken)).FindActiveMember(assignee.Id, assignee.Email) is null)
        {
            return;
        }

        var actor = string.IsNullOrWhiteSpace(item.UpdatedByEmail)
            ? null
            : await developerRepository.GetByEmailAsync(item.UpdatedByEmail, cancellationToken);
        var project = await projectRepository.GetByIdAsync(item.ProjectId, cancellationToken);
        await notificationPublisher.PublishTaskAssignedAsync(
            new TaskAssignedDto(
                item.ProjectId,
                project?.Name ?? item.RepositoryName,
                item.Id,
                item.Title,
                actor?.DisplayName ?? item.UpdatedByEmail ?? "Someone"),
            assignee.Id,
            cancellationToken);
    }

    private static ServiceResult<PlanItemDto> AssigneeNotMember()
        => ServiceResult<PlanItemDto>.BadRequest(ApiErrorCodes.BadRequest, "The assignee must be a member of this project.");

    public async Task<ServiceResult<List<PlanItemDto>>> ImportFromMarkdownAsync(
        Guid projectId,
        Guid requesterDeveloperId,
        string requesterEmail,
        bool isGlobalAdmin,
        string markdown,
        CancellationToken cancellationToken = default)
    {
        var access = await projectRepository.EnsureAccessAsync(
            projectId, requesterDeveloperId, requesterEmail, isGlobalAdmin, cancellationToken);
        if (!access.IsSuccess)
            return ServiceResult<List<PlanItemDto>>.Fail(access.Error!.ErrorCode, access.Error.StatusCode, access.Error.Message);

        var project = access.Value!;

        var utcNow = timeProvider.GetUtcNow().UtcDateTime;
        var parsedEntities = new List<ProjectPlanItemEntity>();
        string? currentMilestone = null;
        string? currentSection = null;
        var milestoneLevel = 0;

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
                var level = headingMatch.Groups[1].Length;
                var heading = Truncate(headingMatch.Groups[2].Value.Trim());
                var milestoneMatch = MilestoneHeadingRegex().Match(heading);
                if (milestoneMatch.Success)
                {
                    currentMilestone = milestoneMatch.Groups[1].Success ? milestoneMatch.Groups[1].Value : heading;
                    currentSection = null;
                    milestoneLevel = level;
                }
                else
                {
                    // A heading at the milestone's own level or above closes that milestone.
                    if (level <= milestoneLevel)
                        currentMilestone = null;
                    currentSection = heading;
                }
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
            var priority = string.Empty; // Empty = no tag in the file, so a sync keeps the priority set on the board.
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
                Title = Truncate(cleanTitle),
                Milestone = currentMilestone,
                Section = currentSection,
                Status = status,
                Priority = priority,
                TargetFilesJson = JsonSerializer.Serialize(targetFiles),
                CreatedAtUtc = utcNow,
                UpdatedAtUtc = utcNow,
                UpdatedByEmail = requesterEmail
            });
        }

        if (parsedEntities.Count == 0)
            return ServiceResult<List<PlanItemDto>>.Ok([]);

        // shortcut: matching is read-then-write, so two simultaneous first syncs can duplicate tasks; add a unique key if teams hit it.
        var boardItems = await planRepository.GetByProjectAsync(project.Id, cancellationToken);
        var matches = MatchToBoard(parsedEntities, boardItems);

        var created = parsedEntities.Where(p => !matches.ContainsKey(p)).ToList();
        foreach (var item in created.Where(i => i.Priority.Length == 0))
            item.Priority = "Medium";
        await planRepository.AddRangeAsync(created, cancellationToken);

        var synced = new List<PlanItemDto>();
        foreach (var parsed in parsedEntities)
        {
            var isExisting = matches.TryGetValue(parsed, out var boardItem);
            var item = boardItem ?? parsed;
            if (isExisting)
            {
                if (!ApplyPlanFile(item, parsed))
                {
                    synced.Add(ToDto(item));
                    continue;
                }

                item.UpdatedAtUtc = utcNow;
                item.UpdatedByEmail = requesterEmail;
                await planRepository.UpdateAsync(item, cancellationToken);
            }

            var dto = ToDto(item);
            synced.Add(dto);
            await notificationPublisher.PublishPlanItemUpdatedAsync(dto, cancellationToken);
        }

        return ServiceResult<List<PlanItemDto>>.Ok(synced);
    }

    private static Dictionary<ProjectPlanItemEntity, ProjectPlanItemEntity> MatchToBoard(
        List<ProjectPlanItemEntity> parsedItems,
        List<ProjectPlanItemEntity> boardItems)
    {
        var available = boardItems.ToList();
        var matches = new Dictionary<ProjectPlanItemEntity, ProjectPlanItemEntity>();

        // Exact place first, then title only, so a task moved to another milestone or section is updated, not duplicated.
        foreach (var requireSamePlace in new[] { true, false })
        {
            foreach (var parsed in parsedItems)
            {
                if (matches.ContainsKey(parsed))
                    continue;

                var match = available.Find(b =>
                    IsSame(b.Title, parsed.Title)
                    && (!requireSamePlace || (IsSame(b.Milestone, parsed.Milestone) && IsSame(b.Section, parsed.Section))));
                if (match is null)
                    continue;

                matches[parsed] = match;
                available.Remove(match);
            }
        }

        return matches;
    }

    private static bool ApplyPlanFile(ProjectPlanItemEntity item, ProjectPlanItemEntity parsed)
    {
        var before = (item.Status, item.Priority, item.Milestone, item.Section, item.TargetFilesJson);

        // Status only moves forward: an unchecked box must not undo progress recorded on the board.
        if (parsed.Status > item.Status)
            item.Status = parsed.Status;
        if (parsed.Priority.Length > 0)
            item.Priority = parsed.Priority;
        if (parsed.TargetFilesJson != "[]")
            item.TargetFilesJson = parsed.TargetFilesJson;
        item.Milestone = parsed.Milestone ?? item.Milestone;
        item.Section = parsed.Section ?? item.Section;

        return before != (item.Status, item.Priority, item.Milestone, item.Section, item.TargetFilesJson);
    }

    private static bool IsSame(string? left, string? right)
        => string.Equals(left, right, StringComparison.OrdinalIgnoreCase);

    private static string Truncate(string value) => value.Length <= 200 ? value : value[..200];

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
            var projectAccess = await projectRepository.EnsureAccessAsync(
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
            var itemProjectAccess = await projectRepository.EnsureAccessAsync(
                existing.ProjectId,
                requesterDeveloperId ?? Guid.Empty,
                actorEmail ?? string.Empty,
                isGlobalAdmin,
                cancellationToken);
            if (!itemProjectAccess.IsSuccess)
                return ServiceResult<PlanItemDto>.Fail(itemProjectAccess.Error!.ErrorCode, itemProjectAccess.Error.StatusCode, itemProjectAccess.Error.Message);
        }

        if (!string.IsNullOrWhiteSpace(request.AssigneeEmail)
            && !await IsProjectMemberAsync(existing.ProjectId, request.AssigneeEmail.Trim(), cancellationToken))
        {
            return AssigneeNotMember();
        }

        var previousAssignee = existing.AssigneeEmail;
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
        existing.UpdatedByEmail = actorEmail;
        var updated = await planRepository.UpdateAsync(existing, cancellationToken);
        if (updated is null)
            return ServiceResult<PlanItemDto>.NotFound(ApiErrorCodes.PlanItemNotFound, "Plan item not found.");

        var dto = ToDto(updated);
        await notificationPublisher.PublishPlanItemUpdatedAsync(dto, cancellationToken);
        await NotifyAssigneeAsync(dto, previousAssignee, cancellationToken);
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
        var access = await projectRepository.EnsureAccessAsync(projectId, requesterDeveloperId, requesterEmail, isGlobalAdmin, cancellationToken);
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
                TargetFilesJson = JsonSerializer.Serialize(new[] { "Hubs/TeamHub.cs" }),
                CreatedAtUtc = utcNow.AddDays(-1),
                UpdatedAtUtc = utcNow.AddHours(-6)
            }
        };

        await planRepository.AddRangeAsync(seed, cancellationToken);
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
            e.UpdatedAtUtc,
            e.Milestone,
            e.Section,
            e.UpdatedByEmail);
    }

    [GeneratedRegex(@"^[-*]\s*\[([ xX/~])\]\s+(.+)$")]
    private static partial Regex ChecklistLineRegex();

    [GeneratedRegex(@"^(#{1,6})\s+(.+)$")]
    private static partial Regex HeadingLineRegex();

    // "Milestone: Login" is stored as "Login"; "Milestone 1: Login" keeps its number.
    [GeneratedRegex(@"^Milestone(?:\s*:\s*(.+)|\s+\d.*)$", RegexOptions.IgnoreCase)]
    private static partial Regex MilestoneHeadingRegex();

    [GeneratedRegex(@"\[(Critical|High|Medium|Low)\]", RegexOptions.IgnoreCase)]
    private static partial Regex PriorityTagRegex();

    [GeneratedRegex(@"`([^`\s]+\.[a-zA-Z0-9]{1,10})`")]
    private static partial Regex BacktickFileRegex();

    [GeneratedRegex(@"\s{2,}")]
    private static partial Regex CollapseWhitespaceRegex();
}
