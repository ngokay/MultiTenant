namespace ETC.Database.Application.Models;

public sealed record TenantDataSourceCacheStatistics(
    int DataSourceCount,
    int ActiveTenantCount,
    int RetiringDataSourceCount,
    int ActiveLeaseCount);
