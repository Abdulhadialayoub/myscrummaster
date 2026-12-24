using MSM.BL.Abstract;
using MSM.BL.Helpers;
using MSM.COMMON.Dtos;
using MSM.COMMON.Errors;
using MSM.COMMON.Results;
using MSM.DAL.Abstract;
using MSM.DAL.Entities;

namespace MSM.BL.Concrete;

public class ProjectDiagramService(
    IProjectDiagramRepository diagramRepository,
    IProjectRepository projectRepository,
    ITeamNotificationPublisher notificationPublisher,
    TimeProvider timeProvider) : IProjectDiagramService
{
    private const int MaxDiagrams = 50;

    public async Task<ServiceResult<List<ProjectDiagramDto>>> GetAsync(
        Guid projectId,
        Guid requesterDeveloperId,
        string requesterEmail,
        bool isGlobalAdmin,
        CancellationToken cancellationToken = default)
    {
        var access = await projectRepository.EnsureAccessAsync(
            projectId, requesterDeveloperId, requesterEmail, isGlobalAdmin, cancellationToken);
        if (!access.IsSuccess)
            return ServiceResult<List<ProjectDiagramDto>>.Fail(access.Error!.ErrorCode, access.Error.StatusCode, access.Error.Message);

        var diagrams = await diagramRepository.GetByProjectAsync(projectId, cancellationToken);
        return ServiceResult<List<ProjectDiagramDto>>.Ok([.. diagrams.Select(ToDto)]);
    }

    public async Task<ServiceResult<ProjectDiagramDto>> SaveAsync(
        Guid projectId,
        Guid requesterDeveloperId,
        string requesterEmail,
        bool isGlobalAdmin,
        SaveDiagramRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var access = await projectRepository.EnsureAccessAsync(
            projectId, requesterDeveloperId, requesterEmail, isGlobalAdmin, cancellationToken);
        if (!access.IsSuccess)
            return ServiceResult<ProjectDiagramDto>.Fail(access.Error!.ErrorCode, access.Error.StatusCode, access.Error.Message);

        var title = request.Title.Trim();
        var diagrams = await diagramRepository.GetByProjectAsync(projectId, cancellationToken);
        var existing = diagrams.Find(d => string.Equals(d.Title, title, StringComparison.OrdinalIgnoreCase));
        if (existing is null && diagrams.Count >= MaxDiagrams)
            return ServiceResult<ProjectDiagramDto>.Conflict(ApiErrorCodes.Conflict, $"A project can have up to {MaxDiagrams} diagrams. Delete one first.");

        var entity = new ProjectDiagramEntity
        {
            Id = existing?.Id ?? Guid.NewGuid(),
            ProjectId = projectId,
            Title = title,
            Kind = request.Kind,
            Source = request.Source.Trim(),
            UpdatedAtUtc = timeProvider.GetUtcNow().UtcDateTime,
            UpdatedByEmail = requesterEmail
        };
        await diagramRepository.SaveAsync(entity, cancellationToken);
        await notificationPublisher.PublishDiagramsChangedAsync(projectId, access.Value!.RepositoryName, cancellationToken);
        return ServiceResult<ProjectDiagramDto>.Ok(ToDto(entity));
    }

    public async Task<ServiceResult> DeleteAsync(
        Guid projectId,
        Guid diagramId,
        Guid requesterDeveloperId,
        string requesterEmail,
        bool isGlobalAdmin,
        CancellationToken cancellationToken = default)
    {
        var access = await projectRepository.EnsureAccessAsync(
            projectId, requesterDeveloperId, requesterEmail, isGlobalAdmin, cancellationToken);
        if (!access.IsSuccess)
            return ServiceResult.Fail(access.Error!.ErrorCode, access.Error.StatusCode, access.Error.Message);

        if (!await diagramRepository.DeleteAsync(projectId, diagramId, cancellationToken))
            return ServiceResult.NotFound(ApiErrorCodes.NotFound, "Diagram not found.");

        await notificationPublisher.PublishDiagramsChangedAsync(projectId, access.Value!.RepositoryName, cancellationToken);
        return ServiceResult.Ok();
    }

    private static ProjectDiagramDto ToDto(ProjectDiagramEntity e)
        => new(e.Id, e.ProjectId, e.Title, e.Kind, e.Source, e.UpdatedAtUtc, e.UpdatedByEmail);
}
