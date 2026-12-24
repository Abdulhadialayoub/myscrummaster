using MSM.DAL.Abstract;

namespace MSM.DAL.Concrete.InMemory;

public class InMemorySystemSettingsRepository : ISystemSettingsRepository
{
    private int? _activityRetentionHours;

    public Task<int?> GetActivityRetentionHoursAsync(CancellationToken cancellationToken = default)
        => Task.FromResult(_activityRetentionHours);

    public Task SetActivityRetentionHoursAsync(int hours, CancellationToken cancellationToken = default)
    {
        _activityRetentionHours = hours;
        return Task.CompletedTask;
    }
}
