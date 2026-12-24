using MSM.COMMON.Dtos;
using MSM.COMMON.Results;

namespace MSM.BL.Abstract;

public interface IProjectDiagramService
{
    Task<ServiceResult<List<ProjectDiagramDto>>> GetAsync(
        Guid projectId,
        Guid requesterDeveloperId,
        string requesterEmail,
        bool isGlobalAdmin,
        CancellationToken cancellationToken = default);

    /// <summary>Adds the diagram, or replaces the one with the same title.</summary>
    Task<ServiceResult<ProjectDiagramDto>> SaveAsync(
        Guid projectId,
        Guid requesterDeveloperId,
        string requesterEmail,
        bool isGlobalAdmin,
        SaveDiagramRequestDto request,
        CancellationToken cancellationToken = default);

    Task<ServiceResult> DeleteAsync(
        Guid projectId,
        Guid diagramId,
        Guid requesterDeveloperId,
        string requesterEmail,
        bool isGlobalAdmin,
        CancellationToken cancellationToken = default);
}
