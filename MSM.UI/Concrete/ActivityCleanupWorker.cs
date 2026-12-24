using MSM.BL.Abstract;

namespace MSM.UI.Concrete;

/// <summary>Deletes old activity when the server starts and then every hour.</summary>
public class ActivityCleanupWorker(
    IServiceScopeFactory scopeFactory,
    TimeProvider timeProvider,
    ILogger<ActivityCleanupWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromHours(1), timeProvider);
        do
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var deleted = await scope.ServiceProvider.GetRequiredService<IActivityRetentionService>().DeleteOldActivityAsync(stoppingToken);
                if (deleted > 0)
                    logger.LogInformation("Deleted {Count} old activity records.", deleted);
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !stoppingToken.IsCancellationRequested)
            {
                // An unhandled error here would stop the whole server; the next hour tries again.
                logger.LogError(ex, "Old activity could not be deleted.");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
