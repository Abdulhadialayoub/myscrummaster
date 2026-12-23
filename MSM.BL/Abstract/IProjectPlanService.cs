using MSM.COMMON.Dtos;
using MSM.COMMON.Results;

namespace MSM.BL.Abstract;

public interface IProjectPlanService
{
    Task<ServiceResult<List<PlanItemDto>>> GetPlanByProjectAsync(
        Guid projectId,
        Guid requesterDeveloperId,
        string requesterEmail,
        bool isGlobalAdmin,
        CancellationToken cancellationToken = default);

    Task<List<PlanItemDto>> GetPlanByRepositoryAsync(
        string repositoryName,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<PlanItemDto>> CreateItemAsync(
        Guid projectId,
        Guid requesterDeveloperId,
        string requesterEmail,
        bool isGlobalAdmin,
        CreatePlanItemRequestDto request,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<List<PlanItemDto>>> ImportFromMarkdownAsync(
        Guid projectId,
        Guid requesterDeveloperId,
        string requesterEmail,
        bool isGlobalAdmin,
        string markdown,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<PlanItemDto>> UpdateItemAsync(
        Guid? expectedProjectId,
        Guid itemId,
        Guid? requesterDeveloperId,
        string? actorEmail,
        string? actorName,
        bool isGlobalAdmin,
        UpdatePlanItemRequestDto request,
        CancellationToken cancellationToken = default);

    Task<ServiceResult> DeleteItemAsync(
        Guid projectId,
        Guid itemId,
        Guid requesterDeveloperId,
        string requesterEmail,
        bool isGlobalAdmin,
        CancellationToken cancellationToken = default);

    Task EnsureDefaultPlanItemsAsync(
        Guid projectId,
        string repositoryName,
        CancellationToken cancellationToken = default);
}
