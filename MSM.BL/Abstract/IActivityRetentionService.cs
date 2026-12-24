using MSM.COMMON.Dtos;

namespace MSM.BL.Abstract;

public interface IActivityRetentionService
{
    Task<ActivityRetentionDto> GetAsync(CancellationToken cancellationToken = default);

    Task<ActivityRetentionDto> UpdateAsync(int hours, CancellationToken cancellationToken = default);

    /// <summary>Deletes activity older than the chosen time and returns how many records that was.</summary>
    Task<int> DeleteOldActivityAsync(CancellationToken cancellationToken = default);
}
