using ETC.Database.Application.Abstractions;
using ETC.Database.Infrastructure.Configurations;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ETC.Database.Infrastructure.Cache;

public sealed class TenantDataSourceEvictionService(
    ITenantDataSourceManager manager,
    IOptions<DatabaseCoreOptions> options,
    ILogger<TenantDataSourceEvictionService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(options.Value.EvictionInterval);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await manager.EvictIdleAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Tenant data source eviction cycle failed.");
            }
        }
    }
}
