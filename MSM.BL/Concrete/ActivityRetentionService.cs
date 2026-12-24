using Microsoft.Extensions.Options;
using MSM.BL.Abstract;
using MSM.BL.Options;
using MSM.COMMON.Dtos;
using MSM.DAL.Abstract;

namespace MSM.BL.Concrete;

/// <summary>Removes old commits, pull requests and task claims. Accounts, projects and plans are never touched.</summary>
public class ActivityRetentionService(
    ISystemSettingsRepository settingsRepository,
    IRepositoryEventRepository eventRepository,
    ITaskClaimRepository taskClaimRepository,
    IOptions<MsmOptions> msmOptions,
    TimeProvider timeProvider) : IActivityRetentionService
{
    public async Task<ActivityRetentionDto> GetAsync(CancellationToken cancellationToken = default)
        => new(await settingsRepository.GetActivityRetentionHoursAsync(cancellationToken) ?? msmOptions.Value.ActivityRetentionHours);

    public async Task<ActivityRetentionDto> UpdateAsync(int hours, CancellationToken cancellationToken = default)
    {
        await settingsRepository.SetActivityRetentionHoursAsync(hours, cancellationToken);
        return new ActivityRetentionDto(hours);
    }

    public async Task<int> DeleteOldActivityAsync(CancellationToken cancellationToken = default)
    {
        var hours = (await GetAsync(cancellationToken)).Hours;
        if (hours <= 0)
            return 0;

        var cutoffUtc = timeProvider.GetUtcNow().UtcDateTime.AddHours(-hours);
        return await eventRepository.DeleteOlderThanAsync(cutoffUtc, cancellationToken)
            + await taskClaimRepository.DeleteExpiredBeforeAsync(cutoffUtc, cancellationToken);
    }
}
