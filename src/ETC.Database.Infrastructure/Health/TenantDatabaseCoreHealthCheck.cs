using ETC.Database.Application.Abstractions;
using ETC.Database.Infrastructure.Cache;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace ETC.Database.Infrastructure.Health;

public sealed class TenantDatabaseCoreHealthCheck(
    IRedisConnectionAccessor redis,
    ITenantDataSourceManager dataSourceManager) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        using var connection = redis.Acquire();
        if (!connection.Multiplexer.IsConnected)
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
