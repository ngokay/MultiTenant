using ETC.Database.Application.Abstractions;
using ETC.Database.Infrastructure.Configurations;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ETC.Database.Infrastructure.Health;

public sealed class TenantDatabaseHealthMonitor(
    ITenantDataSourceManager dataSourceManager,
    IOptionsMonitor<DatabaseCoreOptions> options,
    ILogger<TenantDatabaseHealthMonitor> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(options.CurrentValue.HealthCheckInterval, stoppingToken);
                var results = await dataSourceManager.CheckActiveHealthAsync(
                    options.CurrentValue.HealthCheckConcurrency,
                    stoppingToken);

                foreach (var result in results.Where(static result => !result.IsHealthy))
                {
                    logger.LogWarning(
                        "Tenant database health check failed for {TenantCode} (version {Version}): {Error}",
                        result.TenantCode,
                        result.Version,
                        result.Error);
                }

                logger.LogDebug("Tenant database health monitor checked {DatabaseCount} active pools; {UnhealthyCount} unhealthy.",
                    results.Count,
                    results.Count(static result => !result.IsHealthy));
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Tenant database health monitor cycle failed.");
            }
        }
    }
}
