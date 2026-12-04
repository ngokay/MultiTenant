using System.Data.Common;
using System.Security.Cryptography;
using System.Text;
using ETC.Database.Application.Abstractions;
using ETC.Database.Application.Models;
using ETC.Database.Domain.Common;
using ETC.Database.Domain.Configurations;
using ETC.Database.Domain.Exceptions;
using ETC.Database.Infrastructure.Configurations;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;

namespace ETC.Database.Infrastructure.Cache;

public sealed class TenantDataSourceCacheManager : ITenantDataSourceManager, IAsyncDisposable
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly Dictionary<string, Entry> _active = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<Entry> _all = [];
    private readonly Dictionary<string, long> _minimumVersions = new(StringComparer.OrdinalIgnoreCase);
    private readonly IOptionsMonitor<DatabaseCoreOptions> _options;
    private readonly ILogger<TenantDataSourceCacheManager> _logger;
    private TaskCompletionSource<bool> _capacityChanged = NewSignal();
    private bool _disposed;

    public TenantDataSourceCacheManager(
        IOptionsMonitor<DatabaseCoreOptions> options,
        ILogger<TenantDataSourceCacheManager> logger)
    {
        _options = options;
        _logger = logger;
    }

    public async ValueTask<IDataSourceLease?> TryAcquireCachedAsync(string tenantCode, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (_disposed)
                throw new ObjectDisposedException(nameof(TenantDataSourceCacheManager));

            if (!_active.TryGetValue(TenantCodeNormalizer.Normalize(tenantCode), out var entry))
                return null;
            if (entry.ValidUntilUtc <= DateTimeOffset.UtcNow)
                return null;
            if (entry.PoolSettingsFingerprint != CreatePoolSettingsFingerprint(_options.CurrentValue))
                return null;

            entry.LeaseCount++;
            entry.LastUsedUtc = DateTimeOffset.UtcNow;
            return new DataSourceLease(this, entry, touchLastUsed: true);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async ValueTask<IDataSourceLease> AcquireAsync(
        TenantDatabaseConfiguration configuration,
        TimeSpan localCacheValidity,
        CancellationToken cancellationToken)
    {
        configuration.Validate();
        if (localCacheValidity <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(localCacheValidity));

        var tenantCode = TenantCodeNormalizer.Normalize(configuration.TenantCode);
        var fingerprint = CreateFingerprint(configuration.ConnectionString);
        var currentOptions = _options.CurrentValue;
        var deadline = DateTimeOffset.UtcNow + currentOptions.CapacityWaitTimeout;
        var poolSettingsFingerprint = CreatePoolSettingsFingerprint(currentOptions);

        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var toDispose = new List<NpgsqlDataSource>();
            Task? waitTask = null;
            IDataSourceLease? acquired = null;

            await _gate.WaitAsync(cancellationToken);
            try
            {
                if (_disposed)
                    throw new ObjectDisposedException(nameof(TenantDataSourceCacheManager));

                var minimumVersion = _minimumVersions.GetValueOrDefault(tenantCode);
                if (minimumVersion > 0 && configuration.Version < minimumVersion)
                    throw new TenantDatabaseVersionConflictException(tenantCode, minimumVersion, configuration.Version);

                // Keep a version watermark even after an idle pool is evicted, so stale Redis data
                // cannot recreate an older pool later in this process lifetime.
                _minimumVersions[tenantCode] = Math.Max(minimumVersion, configuration.Version);

                if (_active.TryGetValue(tenantCode, out var existing))
                {
                    if (existing.Version > configuration.Version)
                        throw new TenantDatabaseVersionConflictException(tenantCode, existing.Version, configuration.Version);

                    if (existing.Version == configuration.Version)
                    {
                        if (!string.Equals(existing.Fingerprint, fingerprint, StringComparison.Ordinal))
                            throw new TenantDatabaseVersionConflictException(tenantCode, existing.Version, configuration.Version);

                        if (existing.PoolSettingsFingerprint == poolSettingsFingerprint)
                        {
                            existing.ValidUntilUtc = DateTimeOffset.UtcNow + localCacheValidity;
                            existing.LastUsedUtc = DateTimeOffset.UtcNow;
                            existing.LeaseCount++;
                            acquired = new DataSourceLease(this, existing, touchLastUsed: true);
                        }
                        else
                        {
                            _active.Remove(tenantCode);
                            RetireEntry(existing, toDispose);
                        }
                    }
                    else
                    {
                        _active.Remove(tenantCode);
                        RetireEntry(existing, toDispose);
                    }
                }

                if (acquired is null)
                {
                    if (_all.Count >= currentOptions.MaximumDataSources)
                    {
                        while (_all.Count >= currentOptions.MaximumDataSources)
                        {
                            var victim = _all
                                .Where(static entry => entry.LeaseCount == 0)
                                .OrderBy(static entry => entry.LastUsedUtc)
                                .FirstOrDefault();

                            if (victim is null)
                                break;

                            if (_active.TryGetValue(victim.TenantCode, out var activeEntry) && ReferenceEquals(activeEntry, victim))
                                _active.Remove(victim.TenantCode);
                            RetireEntry(victim, toDispose);
                        }
                    }

                    if (_all.Count < currentOptions.MaximumDataSources)
                    {
                        var builder = new NpgsqlConnectionStringBuilder(configuration.ConnectionString)
                        {
                            Pooling = true,
                            MinPoolSize = currentOptions.MinimumPoolSize,
                            MaxPoolSize = currentOptions.MaximumPoolSize,
                            Timeout = currentOptions.ConnectionTimeoutSeconds
                        };
                        var dataSource = new NpgsqlDataSourceBuilder(builder.ConnectionString).Build();
                        var entry = new Entry(
                            tenantCode,
                            configuration.Version,
                            fingerprint,
                            poolSettingsFingerprint,
                            dataSource,
                            DateTimeOffset.UtcNow + localCacheValidity);
                        entry.LeaseCount = 1;
                        _active[tenantCode] = entry;
                        _all.Add(entry);
                        acquired = new DataSourceLease(this, entry, touchLastUsed: true);
                        _logger.LogInformation("Created NpgsqlDataSource pool for tenant {TenantCode}, version {Version}.", tenantCode, configuration.Version);
                    }
                    else
                    {
                        waitTask = _capacityChanged.Task;
                    }
                }
            }
            finally
            {
                _gate.Release();
            }

            foreach (var dataSource in toDispose)
                await dataSource.DisposeAsync();

            if (acquired is not null)
                return acquired;

            var remaining = deadline - DateTimeOffset.UtcNow;
            if (remaining <= TimeSpan.Zero)
                throw new DataSourceCapacityExceededException(currentOptions.MaximumDataSources, currentOptions.CapacityWaitTimeout);

            try
            {
                await waitTask!.WaitAsync(remaining, cancellationToken);
            }
            catch (TimeoutException)
            {
                throw new DataSourceCapacityExceededException(currentOptions.MaximumDataSources, currentOptions.CapacityWaitTimeout);
            }
        }
    }

    public async ValueTask RetireOlderThanAsync(string tenantCode, long versionExclusive, CancellationToken cancellationToken)
    {
        var toDispose = new List<NpgsqlDataSource>();
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var normalized = TenantCodeNormalizer.Normalize(tenantCode);
            _minimumVersions[normalized] = Math.Max(_minimumVersions.GetValueOrDefault(normalized), versionExclusive);
            if (_active.TryGetValue(normalized, out var entry) && entry.Version < versionExclusive)
            {
                _active.Remove(normalized);
                RetireEntry(entry, toDispose);
            }
        }
        finally
        {
            _gate.Release();
        }

        foreach (var dataSource in toDispose)
            await dataSource.DisposeAsync();
    }

    public async ValueTask EvictIdleAsync(CancellationToken cancellationToken)
    {
        var cutoff = DateTimeOffset.UtcNow - _options.CurrentValue.IdleTimeout;
        var toDispose = new List<NpgsqlDataSource>();
        await _gate.WaitAsync(cancellationToken);
        try
        {
            foreach (var entry in _all.Where(entry => entry.LeaseCount == 0 && entry.LastUsedUtc <= cutoff).ToArray())
            {
                if (_active.TryGetValue(entry.TenantCode, out var activeEntry) && ReferenceEquals(activeEntry, entry))
                    _active.Remove(entry.TenantCode);
                RetireEntry(entry, toDispose);
            }
        }
        finally
        {
            _gate.Release();
        }

        foreach (var dataSource in toDispose)
            await dataSource.DisposeAsync();
    }

    public async ValueTask<TenantDataSourceCacheStatistics> GetStatisticsAsync(CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            return new TenantDataSourceCacheStatistics(
                _all.Count,
                _active.Count,
                _all.Count(static entry => entry.Retired),
                _all.Sum(static entry => entry.LeaseCount));
        }
        finally
        {
            _gate.Release();
        }
    }

    public async ValueTask<IReadOnlyList<TenantDatabaseHealthResult>> CheckActiveHealthAsync(
        int concurrencyLimit,
        CancellationToken cancellationToken)
    {
        if (concurrencyLimit < 1)
            throw new ArgumentOutOfRangeException(nameof(concurrencyLimit));

        var leases = new List<IDataSourceLease>();
        await _gate.WaitAsync(cancellationToken);
        try
        {
            foreach (var entry in _active.Values)
            {
                if (entry.Retired)
                    continue;
                entry.LeaseCount++;
                leases.Add(new DataSourceLease(this, entry, touchLastUsed: false));
            }
        }
        finally
        {
            _gate.Release();
        }

        using var limiter = new SemaphoreSlim(concurrencyLimit, concurrencyLimit);
        var checks = leases.Select(async lease =>
        {
            var acquiredSlot = false;
            try
            {
                await limiter.WaitAsync(cancellationToken);
                acquiredSlot = true;

                await using var connection = await lease.DataSource.OpenConnectionAsync(cancellationToken);
                await using var command = connection.CreateCommand();
                command.CommandText = "SELECT 1;";
                _ = await command.ExecuteScalarAsync(cancellationToken);
                return new TenantDatabaseHealthResult(lease.TenantCode, lease.Version, true, DateTimeOffset.UtcNow);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                return new TenantDatabaseHealthResult(
                    lease.TenantCode,
                    lease.Version,
                    false,
                    DateTimeOffset.UtcNow,
                    exception.GetType().Name);
            }
            finally
            {
                if (acquiredSlot)
                    limiter.Release();
                await lease.DisposeAsync();
            }
        });

        return await Task.WhenAll(checks);
    }

    private async ValueTask ReleaseAsync(Entry entry, bool touchLastUsed)
    {
        NpgsqlDataSource? toDispose = null;
        await _gate.WaitAsync();
        try
        {
            if (entry.LeaseCount <= 0)
                return;

            entry.LeaseCount--;
            if (touchLastUsed)
                entry.LastUsedUtc = DateTimeOffset.UtcNow;
            if (entry.LeaseCount == 0)
                SignalCapacityChanged(); // An active entry with zero leases can now be evicted for capacity.

            if (entry.Retired && entry.LeaseCount == 0 && _all.Remove(entry))
            {
                toDispose = entry.DataSource;
            }
        }
        finally
        {
            _gate.Release();
        }

        if (toDispose is not null)
            await toDispose.DisposeAsync();
    }

    private void RetireEntry(Entry entry, List<NpgsqlDataSource> toDispose)
    {
        entry.Retired = true;
        if (entry.LeaseCount == 0 && _all.Remove(entry))
        {
            toDispose.Add(entry.DataSource);
            SignalCapacityChanged();
        }
    }

    private void SignalCapacityChanged()
    {
        var previous = _capacityChanged;
        _capacityChanged = NewSignal();
        previous.TrySetResult(true);
    }

    private static TaskCompletionSource<bool> NewSignal() =>
        new(TaskCreationOptions.RunContinuationsAsynchronously);

    private static string CreateFingerprint(string connectionString)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(connectionString));
        return Convert.ToHexString(bytes);
    }

    private static string CreatePoolSettingsFingerprint(DatabaseCoreOptions options) =>
        $"{options.MinimumPoolSize}:{options.MaximumPoolSize}:{options.ConnectionTimeoutSeconds}";

    public async ValueTask DisposeAsync()
    {
        var toDispose = new List<NpgsqlDataSource>();
        await _gate.WaitAsync();
        try
        {
            if (_disposed)
                return;
            _disposed = true;
            _active.Clear();
            foreach (var entry in _all.ToArray())
            {
                entry.Retired = true;
                if (entry.LeaseCount == 0 && _all.Remove(entry))
                    toDispose.Add(entry.DataSource);
            }
            SignalCapacityChanged();
        }
        finally
        {
            _gate.Release();
        }

        foreach (var dataSource in toDispose)
            await dataSource.DisposeAsync();
    }

    private sealed class Entry(
        string tenantCode,
        long version,
        string fingerprint,
        string poolSettingsFingerprint,
        NpgsqlDataSource dataSource,
        DateTimeOffset validUntilUtc)
    {
        public string TenantCode { get; } = tenantCode;
        public long Version { get; } = version;
        public string Fingerprint { get; } = fingerprint;
        public string PoolSettingsFingerprint { get; } = poolSettingsFingerprint;
        public NpgsqlDataSource DataSource { get; } = dataSource;
        public DateTimeOffset ValidUntilUtc { get; set; } = validUntilUtc;
        public DateTimeOffset LastUsedUtc { get; set; } = DateTimeOffset.UtcNow;
        public int LeaseCount { get; set; }
        public bool Retired { get; set; }
    }

    private sealed class DataSourceLease(TenantDataSourceCacheManager owner, Entry entry, bool touchLastUsed) : IDataSourceLease
    {
        private TenantDataSourceCacheManager? _owner = owner;
        public string TenantCode => entry.TenantCode;
        public long Version => entry.Version;
        public DbDataSource DataSource => entry.DataSource;

        public async ValueTask DisposeAsync()
        {
            var currentOwner = Interlocked.Exchange(ref _owner, null);
            if (currentOwner is not null)
                await currentOwner.ReleaseAsync(entry, touchLastUsed);
        }
    }
}
