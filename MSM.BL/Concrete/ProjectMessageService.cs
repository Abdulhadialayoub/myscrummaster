using Microsoft.Extensions.Options;
using MSM.BL.Abstract;
using MSM.BL.Helpers;
using MSM.BL.Options;
using MSM.COMMON.Dtos;
using MSM.COMMON.Errors;
using MSM.COMMON.Results;
using MSM.DAL.Abstract;
using MSM.DAL.Entities;

namespace MSM.BL.Concrete;

public class ProjectMessageService(
    IProjectMessageRepository messageRepository,
    IProjectRepository projectRepository,
    IProjectPlanRepository planRepository,
    ITeamNotificationPublisher notificationPublisher,
    IOptions<MsmOptions> msmOptions,
    TimeProvider timeProvider) : IProjectMessageService
{
    // shortcut: older messages stay stored but cannot be opened, add paging when a conversation gets this long.
    private const int MaxMessages = 200;
    private const string UnreadableText = "This message cannot be read, because the encryption key of the server was changed.";

    public async Task<ServiceResult<List<ProjectMessageDto>>> GetAsync(
        Guid projectId,
        Guid? planItemId,
        Guid requesterDeveloperId,
        string requesterEmail,
        CancellationToken cancellationToken = default)
    {
        var place = await FindPlaceAsync(projectId, planItemId, requesterDeveloperId, requesterEmail, cancellationToken);
        if (!place.IsSuccess)
            return ServiceResult<List<ProjectMessageDto>>.Fail(place.Error!.ErrorCode, place.Error.StatusCode, place.Error.Message);

        var messages = await messageRepository.GetLatestAsync(projectId, planItemId, MaxMessages, cancellationToken);
        var members = await projectRepository.GetMembersAsync(projectId, cancellationToken);
        return ServiceResult<List<ProjectMessageDto>>.Ok([.. messages.Select(m => ToDto(m, Decrypt(m.Text), place.Value, members))]);
    }

    public async Task<ServiceResult<ProjectMessageDto>> PostAsync(
        Guid projectId,
        Guid authorDeveloperId,
        string authorEmail,
        string? authorName,
        PostMessageRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var place = await FindPlaceAsync(projectId, request.PlanItemId, authorDeveloperId, authorEmail, cancellationToken);
        if (!place.IsSuccess)
            return ServiceResult<ProjectMessageDto>.Fail(place.Error!.ErrorCode, place.Error.StatusCode, place.Error.Message);

        var text = request.Text.Trim();
        var entity = new ProjectMessageEntity
        {
            Id = Guid.NewGuid(),
            ProjectId = projectId,
            PlanItemId = request.PlanItemId,
            AuthorEmail = authorEmail.Trim().ToLowerInvariant(),
            AuthorName = authorName,
            Text = TotpHelper.ProtectSecret(text, msmOptions.Value.GetSecretEncryptionKey()),
            CreatedAtUtc = timeProvider.GetUtcNow().UtcDateTime
        };
        await messageRepository.AddAsync(entity, cancellationToken);

        var members = await projectRepository.GetMembersAsync(projectId, cancellationToken);
        var dto = ToDto(entity, text, place.Value, members);
        var readers = members
            .Where(m => m.DeveloperId.HasValue && members.FindActiveMember(m.DeveloperId.Value, m.Email) is not null)
            .Select(m => m.DeveloperId!.Value)
            .ToList();
        await notificationPublisher.PublishMessagePostedAsync(dto, readers, cancellationToken);
        return ServiceResult<ProjectMessageDto>.Ok(dto);
    }

    private async Task<ServiceResult<(ProjectEntity Project, ProjectPlanItemEntity? Item)>> FindPlaceAsync(
        Guid projectId,
        Guid? planItemId,
        Guid developerId,
        string email,
        CancellationToken cancellationToken)
    {
        var access = await projectRepository.EnsureAccessAsync(projectId, developerId, email, isGlobalAdmin: false, cancellationToken);
        if (!access.IsSuccess)
            return ServiceResult<(ProjectEntity, ProjectPlanItemEntity?)>.Fail(access.Error!.ErrorCode, access.Error.StatusCode, access.Error.Message);

        if (planItemId is null)
            return ServiceResult<(ProjectEntity, ProjectPlanItemEntity?)>.Ok((access.Value!, null));

        var item = await planRepository.GetByIdAsync(planItemId.Value, cancellationToken);
        return item?.ProjectId == projectId
            ? ServiceResult<(ProjectEntity, ProjectPlanItemEntity?)>.Ok((access.Value!, item))
            : ServiceResult<(ProjectEntity, ProjectPlanItemEntity?)>.NotFound(ApiErrorCodes.PlanItemNotFound, "Plan item not found.");
    }

    private string Decrypt(string storedText)
    {
        if (TotpHelper.TryUnprotectSecret(storedText, msmOptions.Value, out var text))
            return text;
        // Messages from before encryption are plain text.
        return storedText.StartsWith("v1:", StringComparison.Ordinal) ? UnreadableText : storedText;
    }

    private static ProjectMessageDto ToDto(
        ProjectMessageEntity message,
        string text,
        (ProjectEntity Project, ProjectPlanItemEntity? Item) place,
        IReadOnlyCollection<ProjectMemberEntity> members) => new(
        message.Id,
        message.ProjectId,
        place.Project.Name,
        message.PlanItemId,
        place.Item?.Title,
        message.AuthorEmail,
        message.AuthorName,
        text,
        message.CreatedAtUtc,
        MentionHelper.FindMentions(text, members));
}
