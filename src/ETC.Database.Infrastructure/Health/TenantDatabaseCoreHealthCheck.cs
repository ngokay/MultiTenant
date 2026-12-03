using ETC.Database.Application.Abstractions;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using StackExchange.Redis;

namespace ETC.Database.Infrastructure.Health;

public sealed class TenantDatabaseCoreHealthCheck(
    IConnectionMultiplexer redis,
    ITenantDataSourceManager dataSourceManager) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        if (!redis.IsConnected)
            return HealthCheckResult.Unhealthy("Redis is not connected.");

        var statistics = await dataSourceManager.GetStatisticsAsync(cancellationToken);
        return HealthCheckResult.Healthy("Tenant database infrastructure is available.", new Dictionary<string, object>
        {
            ["dataSourceCount"] = statistics.DataSourceCount,
            ["activeTenantCount"] = statistics.ActiveTenantCount,
            ["retiringDataSourceCount"] = statistics.RetiringDataSourceCount,
            ["activeLeaseCount"] = statistics.ActiveLeaseCount
        });
    }
}
