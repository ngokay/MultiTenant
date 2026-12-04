using ETC.Database.Application.Abstractions;
using ETC.Database.Infrastructure.Configurations;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ETC.Database.Infrastructure.Cache;

public sealed class TenantDataSourceEvictionService(
    ITenantDataSourceManager manager,
    IOptionsMonitor<DatabaseCoreOptions> options,
    ILogger<TenantDataSourceEvictionService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(options.CurrentValue.EvictionInterval, stoppingToken);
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
