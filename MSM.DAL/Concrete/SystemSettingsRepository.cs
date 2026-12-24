using Microsoft.EntityFrameworkCore;
using MSM.DAL.Abstract;
using MSM.DAL.Entities;

namespace MSM.DAL.Concrete;

public class SystemSettingsRepository(MsmDbContext dbContext) : ISystemSettingsRepository
{
    public Task<int?> GetActivityRetentionHoursAsync(CancellationToken cancellationToken = default)
        => dbContext.SystemSettings.Select(s => s.ActivityRetentionHours).SingleOrDefaultAsync(cancellationToken);

    public async Task SetActivityRetentionHoursAsync(int hours, CancellationToken cancellationToken = default)
    {
        var settings = await dbContext.SystemSettings.SingleOrDefaultAsync(cancellationToken);
        if (settings is null)
            dbContext.SystemSettings.Add(settings = new SystemSettingsEntity());

        settings.ActivityRetentionHours = hours;
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
