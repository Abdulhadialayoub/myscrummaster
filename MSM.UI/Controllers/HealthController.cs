using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Distributed;
using MSM.DAL.Concrete;

namespace MSM.UI.Controllers;

[ApiController]
[Route("health")]
public class HealthController(
    IConfiguration configuration,
    IServiceProvider serviceProvider,
    TimeProvider timeProvider) : ControllerBase
{
    [HttpGet]
    [EndpointSummary("Check that the server is running")]
    public IActionResult Get()
    {
        var hasPostgres = !string.IsNullOrWhiteSpace(configuration.GetConnectionString("Postgres"));
        var hasRedis = !string.IsNullOrWhiteSpace(configuration.GetConnectionString("Redis"));

        return Ok(new
        {
            status = "healthy",
            storageMode = hasPostgres ? "PostgreSQL+pgvector" : "InMemory",
            cacheMode = hasRedis ? "Redis" : "InMemory",
            utcNow = timeProvider.GetUtcNow().UtcDateTime
        });
    }

    [HttpGet("ready")]
    [EndpointSummary("Check that the server can reach its database")]
    public async Task<IActionResult> GetReady(CancellationToken cancellationToken)
    {
        var hasPostgres = !string.IsNullOrWhiteSpace(configuration.GetConnectionString("Postgres"));
        var hasRedis = !string.IsNullOrWhiteSpace(configuration.GetConnectionString("Redis"));
        var utcNow = timeProvider.GetUtcNow().UtcDateTime;

        if (hasPostgres)
        {
            try
            {
                var dbContext = serviceProvider.GetService<MsmDbContext>();
                if (dbContext is null || !await dbContext.Database.CanConnectAsync(cancellationToken))
                {
                    return StatusCode(StatusCodes.Status503ServiceUnavailable, new
                    {
                        status = "unhealthy",
                        database = "unreachable",
                        utcNow
                    });
                }
            }
            catch
            {
                return StatusCode(StatusCodes.Status503ServiceUnavailable, new
                {
                    status = "unhealthy",
                    database = "unreachable",
                    utcNow
                });
            }
        }

        if (hasRedis)
        {
            try
            {
                var cache = serviceProvider.GetService<IDistributedCache>();
                if (cache is null)
                {
                    return StatusCode(StatusCodes.Status503ServiceUnavailable, new
                    {
                        status = "unhealthy",
                        redis = "not_registered",
                        utcNow
                    });
                }

                using var pingCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                pingCts.CancelAfter(TimeSpan.FromSeconds(3));
                _ = await cache.GetAsync("msm:health:ping", pingCts.Token);
            }
            catch
            {
                return StatusCode(StatusCodes.Status503ServiceUnavailable, new
                {
                    status = "unhealthy",
                    redis = "unreachable",
                    utcNow
                });
            }
        }

        return Ok(new
        {
            status = "ready",
            storageMode = hasPostgres ? "PostgreSQL+pgvector" : "InMemory",
            cacheMode = hasRedis ? "Redis" : "InMemory",
            utcNow
        });
    }
}
