using ETC.Database.Application.Models;
using ETC.Database.Domain.Configurations;

namespace ETC.Database.Application.Abstractions;

public interface ITenantDataSourceManager
{
    ValueTask<IDataSourceLease?> TryAcquireCachedAsync(string tenantCode, CancellationToken cancellationToken);
    ValueTask<IDataSourceLease> AcquireAsync(TenantDatabaseConfiguration configuration, TimeSpan localCacheValidity, CancellationToken cancellationToken);
    ValueTask RetireOlderThanAsync(string tenantCode, long versionExclusive, CancellationToken cancellationToken);
    ValueTask EvictIdleAsync(CancellationToken cancellationToken);
    ValueTask<TenantDataSourceCacheStatistics> GetStatisticsAsync(CancellationToken cancellationToken);
    ValueTask<IReadOnlyList<TenantDatabaseHealthResult>> CheckActiveHealthAsync(int concurrencyLimit, CancellationToken cancellationToken);
}
