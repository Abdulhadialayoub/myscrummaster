namespace MSM.DAL.Abstract;

public interface ISystemSettingsRepository
{
    /// <returns>Null when nobody changed it in the dashboard.</returns>
    Task<int?> GetActivityRetentionHoursAsync(CancellationToken cancellationToken = default);

    Task SetActivityRetentionHoursAsync(int hours, CancellationToken cancellationToken = default);
}
