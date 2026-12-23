using System.Text.Json;
using Microsoft.Extensions.Options;
using MSM.BL.Abstract;
using MSM.BL.Helpers;
using MSM.BL.Options;
using MSM.COMMON.Dtos;
using MSM.DAL.Abstract;
using MSM.DAL.Entities;

namespace MSM.BL.Concrete;

public class TaskClaimService(
    ITaskClaimRepository taskClaimRepository,
    IDeveloperRepository developerRepository,
    IActiveWorkStore activeWorkStore,
    IBrainNotificationPublisher notificationPublisher,
    IOptions<BrainOptions> brainOptions,
    TimeProvider timeProvider) : ITaskClaimService
{
    public async Task<TaskClaimResponseDto> ClaimAsync(
        TaskClaimRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var utcNow = timeProvider.GetUtcNow().UtcDateTime;
        var expiresAt = utcNow.AddHours(Math.Max(1, brainOptions.Value.DefaultTaskClaimHours));
        var normalizedFiles = (request.PlannedFiles ?? [])
            .Select(PathAndTextHelper.NormalizePath)
            .Where(f => !string.IsNullOrWhiteSpace(f))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        await developerRepository.UpsertAsync(
            request.DeveloperEmail,
            request.DeveloperName,
            azureUniqueName: null,
            utcNow,
            cancellationToken);

        await taskClaimRepository.DeactivateByDeveloperAndRepoAsync(
            request.DeveloperEmail,
            request.RepositoryName,
            cancellationToken);

        var entity = new TaskClaimEntity
        {
            Id = Guid.NewGuid(),
            DeveloperEmail = request.DeveloperEmail.Trim().ToLowerInvariant(),
            DeveloperName = string.IsNullOrWhiteSpace(request.DeveloperName)
                ? null
                : request.DeveloperName.Trim(),
            RepositoryName = request.RepositoryName.Trim(),
            ActiveBranch = string.IsNullOrWhiteSpace(request.ActiveBranch)
                ? "HEAD"
                : request.ActiveBranch.Trim(),
            Summary = request.Summary.Trim(),
            PlannedFilesJson = JsonSerializer.Serialize(normalizedFiles),
            IsActive = true,
            CreatedAtUtc = utcNow,
            ExpiresAtUtc = expiresAt
        };

        await taskClaimRepository.AddAsync(entity, cancellationToken);

        var response = new TaskClaimResponseDto(
            entity.Id,
            entity.DeveloperEmail,
            entity.DeveloperName,
            entity.RepositoryName,
            entity.ActiveBranch,
            entity.Summary,
            normalizedFiles,
            entity.CreatedAtUtc,
            entity.ExpiresAtUtc);

        await activeWorkStore.RecordTaskClaimAsync(response, cancellationToken);
        await notificationPublisher.PublishTaskClaimedAsync(response, cancellationToken);

        return response;
    }
}
