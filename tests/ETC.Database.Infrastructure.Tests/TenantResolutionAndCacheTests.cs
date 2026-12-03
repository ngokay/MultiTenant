using System.Data.Common;
using ETC.Database.Application.Abstractions;
using ETC.Database.Application.Invoices.Commands;
using ETC.Database.Application.Models;
using ETC.Database.Application.Services;
using ETC.Database.Domain.Common;
using ETC.Database.Domain.Configurations;
using ETC.Database.Domain.Customers;
using ETC.Database.Domain.Invoices;
using ETC.Database.Infrastructure.Cache;
using ETC.Database.Infrastructure.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace ETC.Database.Infrastructure.Tests;

public sealed class TenantResolutionAndCacheTests
{
    [Fact]
    public void RedisKeyFormat_UsesSingleColonsAndUpperCaseTenant()
    {
        var key = RedisTenantDatabaseCache.CreateKey(
            "etc:tenant:database:",
            "  tenant_001 ",
            TenantConfigurationSource.Vault);

        Assert.Equal("etc:tenant:database:vault:TENANT_001", key);
        Assert.DoesNotContain("::", key);
    }

    [Fact]
    public void TenantCodeNormalizer_NormalizesAndValidatesInput()
    {
        Assert.Equal("TENANT_001", TenantCodeNormalizer.Normalize("  tenant_001 "));
        Assert.Throws<ArgumentException>(() => TenantCodeNormalizer.Normalize("   "));
        Assert.False(TenantCodeNormalizer.TryNormalize(" ", out _));
        Assert.True(TenantCodeNormalizer.TryNormalize(" tenant_002 ", out var normalized));
        Assert.Equal("TENANT_002", normalized);
    }

    [Fact]
    public async Task ResolutionService_UsesLocalCacheFirst_ThenRedis_ThenSourceProvider()
    {
        var cache = new InMemoryTenantDatabaseCache();
        var dbConfig = new TenantDatabaseConfiguration(
            "TENANT_001",
            "Host=localhost;Port=5433;Database=tenant_001",
            1,
            true,
            DateTimeOffset.UtcNow);
        var dbProvider = new StubConfigurationProvider(TenantConfigurationSource.Database, dbConfig);
        var dataSourceManager = new StubDataSourceManager();
        var options = new StaticOptionsMonitor<TenantDatabaseResolutionOptions>(new TenantDatabaseResolutionOptions
        {
            UseVault = false,
            RedisCacheExpiration = TimeSpan.FromMinutes(2),
            LocalDataSourceCacheValidity = TimeSpan.FromMinutes(1)
        });

        var service = new TenantDatabaseResolutionService(
            cache,
            [dbProvider],
            dataSourceManager,
            options,
            NullLogger<TenantDatabaseResolutionService>.Instance);

        // 1. Cold miss: checks Redis before lock + double-check inside lock, hits provider once, caches in Redis, and acquires local data source.
        await using (var first = await service.ResolveAsync("tenant_001", CancellationToken.None))
        {
            Assert.Equal("TENANT_001", first.TenantCode);
            Assert.Equal(1, dbProvider.CallCount);
            Assert.Equal(2, cache.GetCallCount);
            Assert.Equal(1, cache.SetCallCount);
        }

        // 2. Local cache hit: bypasses Redis and provider completely.
        await using (var second = await service.ResolveAsync("TENANT_001", CancellationToken.None))
        {
            Assert.Equal("TENANT_001", second.TenantCode);
            Assert.Equal(1, dbProvider.CallCount);
            Assert.Equal(2, cache.GetCallCount);
        }

        // 3. Local cache expired: checks Redis first and avoids provider call.
        dataSourceManager.ExpireLocalCache();
        await using (var third = await service.ResolveAsync("TENANT_001", CancellationToken.None))
        {
            Assert.Equal("TENANT_001", third.TenantCode);
            Assert.Equal(1, dbProvider.CallCount);
            Assert.Equal(3, cache.GetCallCount);
        }
    }

    [Fact]
    public void AddTenantDatabaseCore_RejectsDatabaseSource_WhenMasterConnectionStringIsMissing()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["DatabaseCore:RedisConnectionString"] = "localhost:6379,abortConnect=false",
                ["DatabaseCore:MasterConnectionString"] = "",
                ["DatabaseCore:Vault:Address"] = "https://vault.local:8200",
                ["DatabaseCore:Vault:Token"] = "token-123",
                ["TenantDatabaseResolution:UseVault"] = "false"
            })
            .Build();

        var services = new ServiceCollection();
        services.AddTenantDatabaseCore(configuration);

        using var provider = services.BuildServiceProvider();
        Assert.Throws<OptionsValidationException>(() =>
            provider.GetRequiredService<IOptionsMonitor<TenantDatabaseResolutionOptions>>().CurrentValue);
    }

    [Fact]
    public async Task CreateInvoiceCommandHandler_ReturnsExistingInvoice_WhenIdempotencyKeyRepeats()
    {
        var options = new DbContextOptionsBuilder<TestInvoiceDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;

        await using var dbContext = new TestInvoiceDbContext(options);
        var handler = new CreateInvoiceCommandHandler(dbContext);
        var command = new CreateInvoiceCommand(
            Guid.NewGuid(),
            1,
            new DateTime(2026, 12, 3, 0, 0, 0, DateTimeKind.Utc),
            "IDEM-KEY-001",
            null,
            null,
            "Seller",
            "0101234567",
            "Hanoi",
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            1000m,
            80m,
            "vnd",
            null,
            null,
            null,
            "tester",
            [new CreateInvoiceDetailCommand(1, "SP01", "Item", "Unit", 1m, 1000m, 1000m, "8%", 80m)]);

        var first = await handler.Handle(command, CancellationToken.None);
        var second = await handler.Handle(command, CancellationToken.None);

        Assert.Equal(first.Id, second.Id);
        Assert.Equal(first.LookupCode, second.LookupCode);
        Assert.Equal(1, await dbContext.Invoices.CountAsync());
    }

    private sealed class InMemoryTenantDatabaseCache : ITenantDatabaseCache
    {
        private readonly Dictionary<string, TenantDatabaseConfiguration> _store = new(StringComparer.Ordinal);
        public int GetCallCount { get; private set; }
        public int SetCallCount { get; private set; }

        public Task<TenantDatabaseConfiguration?> GetAsync(string tenantCode, TenantConfigurationSource source, CancellationToken cancellationToken)
        {
            GetCallCount++;
            _store.TryGetValue(RedisTenantDatabaseCache.CreateKey("test", tenantCode, source), out var config);
            return Task.FromResult(config);
        }

        public Task SetAsync(TenantDatabaseConfiguration configuration, TenantConfigurationSource source, TimeSpan timeToLive, CancellationToken cancellationToken)
        {
            SetCallCount++;
            _store[RedisTenantDatabaseCache.CreateKey("test", configuration.TenantCode, source)] = configuration;
            return Task.CompletedTask;
        }

        public Task RemoveAsync(string tenantCode, TenantConfigurationSource source, CancellationToken cancellationToken)
        {
            _store.Remove(RedisTenantDatabaseCache.CreateKey("test", tenantCode, source));
            return Task.CompletedTask;
        }
    }

    private sealed class StubConfigurationProvider(
        TenantConfigurationSource source,
        TenantDatabaseConfiguration configuration) : ITenantDatabaseConfigurationProvider
    {
        public TenantConfigurationSource Source => source;
        public int CallCount { get; private set; }

        public Task<TenantDatabaseConfiguration?> GetAsync(string tenantCode, CancellationToken cancellationToken)
        {
            CallCount++;
            return Task.FromResult<TenantDatabaseConfiguration?>(configuration);
        }
    }

    private sealed class StubDataSourceManager : ITenantDataSourceManager
    {
        private TenantDatabaseConfiguration? _cached;
        private bool _localValid;

        public ValueTask<IDataSourceLease?> TryAcquireCachedAsync(string tenantCode, CancellationToken cancellationToken) =>
            ValueTask.FromResult<IDataSourceLease?>(
                _localValid && _cached is not null
                    ? new DummyLease(_cached.TenantCode, _cached.Version)
                    : null);

        public ValueTask<IDataSourceLease> AcquireAsync(TenantDatabaseConfiguration configuration, TimeSpan localCacheValidity, CancellationToken cancellationToken)
        {
            _cached = configuration;
            _localValid = true;
            return ValueTask.FromResult<IDataSourceLease>(new DummyLease(configuration.TenantCode, configuration.Version));
        }

        public void ExpireLocalCache() => _localValid = false;

        public ValueTask RetireOlderThanAsync(string tenantCode, long versionExclusive, CancellationToken cancellationToken) => ValueTask.CompletedTask;
        public ValueTask EvictIdleAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;
        public ValueTask<TenantDataSourceCacheStatistics> GetStatisticsAsync(CancellationToken cancellationToken) =>
            ValueTask.FromResult(new TenantDataSourceCacheStatistics(0, 0, 0, 0));
        public ValueTask<IReadOnlyList<TenantDatabaseHealthResult>> CheckActiveHealthAsync(int concurrencyLimit, CancellationToken cancellationToken) =>
            ValueTask.FromResult<IReadOnlyList<TenantDatabaseHealthResult>>([]);
    }

    private sealed class DummyLease(string tenantCode, long version) : IDataSourceLease
    {
        public string TenantCode => tenantCode;
        public long Version => version;
        public DbDataSource DataSource => throw new NotSupportedException();
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed class StaticOptionsMonitor<T>(T currentValue) : IOptionsMonitor<T>
    {
        public T CurrentValue => currentValue;
        public T Get(string? name) => currentValue;
        public IDisposable? OnChange(Action<T, string?> listener) => null;
    }

    private sealed class TestInvoiceDbContext(DbContextOptions<TestInvoiceDbContext> options)
        : DbContext(options), IApplicationDbContext
    {
        public DbSet<Customer> Customers => Set<Customer>();
        public DbSet<Invoice> Invoices => Set<Invoice>();
        public DbSet<InvoiceDetail> InvoiceDetails => Set<InvoiceDetail>();
    }
}
