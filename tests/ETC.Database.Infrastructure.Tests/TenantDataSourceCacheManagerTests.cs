using Xunit;
using ETC.Database.Domain.Configurations;
using ETC.Database.Infrastructure.Cache;
using ETC.Database.Infrastructure.Configurations;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace ETC.Database.Infrastructure.Tests;

public sealed class TenantDataSourceCacheManagerTests
{
    private static TenantDataSourceCacheManager CreateManager(int maximumDataSources = 10) =>
        new(new StaticOptionsMonitor<DatabaseCoreOptions>(new DatabaseCoreOptions
        {
            MaximumDataSources = maximumDataSources,
            MaximumPoolSize = 5,
            MinimumPoolSize = 0,
            ConnectionTimeoutSeconds = 3,
            IdleTimeout = TimeSpan.FromMinutes(5),
            CapacityWaitTimeout = TimeSpan.FromSeconds(2)
        }), NullLogger<TenantDataSourceCacheManager>.Instance);

    private static TenantDatabaseConfiguration Configuration(string tenant = "TENANT_001", long version = 1) =>
        new(tenant, "Host=localhost;Port=5433;Database=tenant_001;Username=postgres;Password=dev-password", version, true, DateTimeOffset.UtcNow);

    [Fact]
    public async Task Concurrent_acquisitions_for_same_tenant_reuse_one_data_source()
    {
        await using var manager = CreateManager();
        var configuration = Configuration();
        var acquisitions = Enumerable.Range(0, 100)
            .Select(_ => manager.AcquireAsync(configuration, TimeSpan.FromMinutes(1), CancellationToken.None).AsTask());

        var leases = await Task.WhenAll(acquisitions);
        try
        {
            var firstDataSource = leases[0].DataSource;
            Assert.All(leases, lease => Assert.Same(firstDataSource, lease.DataSource));
            var statistics = await manager.GetStatisticsAsync(CancellationToken.None);
            Assert.Equal(1, statistics.DataSourceCount);
            Assert.Equal(100, statistics.ActiveLeaseCount);
        }
        finally
        {
            foreach (var lease in leases)
                await lease.DisposeAsync();
        }
    }

    [Fact]
    public async Task Expired_local_entry_is_revalidated_without_rebuilding_pool_when_version_is_unchanged()
    {
        await using var manager = CreateManager();
        var firstLease = await manager.AcquireAsync(Configuration(), TimeSpan.FromMilliseconds(1), CancellationToken.None);
        var originalDataSource = firstLease.DataSource;
        await firstLease.DisposeAsync();

        await Task.Delay(20);
        var cachedLease = await manager.TryAcquireCachedAsync("TENANT_001", CancellationToken.None);
        Assert.Null(cachedLease);

        var refreshedLease = await manager.AcquireAsync(Configuration(), TimeSpan.FromMinutes(1), CancellationToken.None);
        try
        {
            Assert.Same(originalDataSource, refreshedLease.DataSource);
            Assert.Equal(1, (await manager.GetStatisticsAsync(CancellationToken.None)).DataSourceCount);
        }
        finally
        {
            await refreshedLease.DisposeAsync();
        }
    }


    [Fact]
    public async Task Evicted_pool_keeps_version_watermark_and_rejects_stale_configuration()
    {
        await using var manager = new TenantDataSourceCacheManager(new StaticOptionsMonitor<DatabaseCoreOptions>(new DatabaseCoreOptions
        {
            MaximumDataSources = 2,
            MaximumPoolSize = 5,
            MinimumPoolSize = 0,
            ConnectionTimeoutSeconds = 3,
            IdleTimeout = TimeSpan.FromMilliseconds(1),
            CapacityWaitTimeout = TimeSpan.FromSeconds(2)
        }), NullLogger<TenantDataSourceCacheManager>.Instance);

        var lease = await manager.AcquireAsync(Configuration(version: 4), TimeSpan.FromMinutes(1), CancellationToken.None);
        await lease.DisposeAsync();
        await Task.Delay(20);
        await manager.EvictIdleAsync(CancellationToken.None);

        await Assert.ThrowsAsync<ETC.Database.Domain.Exceptions.TenantDatabaseVersionConflictException>(async () =>
        {
            var staleLease = await manager.AcquireAsync(Configuration(version: 3), TimeSpan.FromMinutes(1), CancellationToken.None);
            await staleLease.DisposeAsync();
        });
    }

    [Fact]
    public async Task New_version_retires_old_pool_but_keeps_it_until_old_lease_is_released()
    {
        await using var manager = CreateManager();
        var oldLease = await manager.AcquireAsync(Configuration(version: 1), TimeSpan.FromMinutes(1), CancellationToken.None);
        var newLease = await manager.AcquireAsync(Configuration(version: 2), TimeSpan.FromMinutes(1), CancellationToken.None);

        var duringRotation = await manager.GetStatisticsAsync(CancellationToken.None);
        Assert.Equal(2, duringRotation.DataSourceCount);
        Assert.Equal(1, duringRotation.RetiringDataSourceCount);

        await oldLease.DisposeAsync();
        var afterRelease = await manager.GetStatisticsAsync(CancellationToken.None);
        Assert.Equal(1, afterRelease.DataSourceCount);
        Assert.Equal(0, afterRelease.RetiringDataSourceCount);
        await newLease.DisposeAsync();
    }

    private sealed class StaticOptionsMonitor<T>(T value) : IOptionsMonitor<T>
    {
        public T CurrentValue => value;
        public T Get(string? name) => value;
        public IDisposable? OnChange(Action<T, string?> listener) => null;
    }
}
