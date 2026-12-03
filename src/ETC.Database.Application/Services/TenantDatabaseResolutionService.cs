using ETC.Database.Application.Common;
using ETC.Database.Application.Abstractions;
using ETC.Database.Application.Models;
using ETC.Database.Domain.Common;
using ETC.Database.Domain.Configurations;
using ETC.Database.Domain.Exceptions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ETC.Database.Application.Services;

public sealed class TenantDatabaseResolutionService(
    ITenantDatabaseCache cache,
    IEnumerable<ITenantDatabaseConfigurationProvider> configurationProviders,
    ITenantDataSourceManager dataSourceManager,
    IOptionsMonitor<TenantDatabaseResolutionOptions> resolutionOptions,
    ILogger<TenantDatabaseResolutionService> logger) : ITenantDatabaseResolutionService
{
    private readonly AsyncKeyedLock _tenantLocks = new();
    private readonly IOptionsMonitor<TenantDatabaseResolutionOptions> _resolutionOptions = resolutionOptions;
    private readonly TenantConfigurationSource _configurationSource = resolutionOptions.CurrentValue.UseVault
        ? TenantConfigurationSource.Vault
        : TenantConfigurationSource.Database;
    private readonly IReadOnlyDictionary<TenantConfigurationSource, ITenantDatabaseConfigurationProvider> _providers =
        configurationProviders.ToDictionary(provider => provider.Source);

    public async Task<ResolvedTenantDatabase> ResolveAsync(string tenantCode, CancellationToken cancellationToken)
    {
        var normalizedCode = TenantCodeNormalizer.Normalize(tenantCode);
        var source = _configurationSource;

        var localLease = await dataSourceManager.TryAcquireCachedAsync(normalizedCode, cancellationToken);
        if (localLease is not null)
            return new ResolvedTenantDatabase(localLease);

        var configuration = await TryGetCacheAsync(normalizedCode, source, cancellationToken);
        if (configuration is not null)
            return await CreateLeaseAsync(configuration, normalizedCode, source, cancellationToken);

        using var tenantLock = await _tenantLocks.AcquireAsync(normalizedCode, cancellationToken);
        configuration = await GetConfigurationAsync(normalizedCode, source, cancellationToken);
        if (configuration is null)
            throw new TenantDatabaseNotFoundException(normalizedCode);

        return await CreateLeaseAsync(configuration, normalizedCode, source, cancellationToken);
    }

    private async Task<ResolvedTenantDatabase> CreateLeaseAsync(
        TenantDatabaseConfiguration configuration,
        string tenantCode,
        TenantConfigurationSource source,
        CancellationToken cancellationToken)
    {
        await ValidateConfigurationAsync(configuration, tenantCode, cancellationToken);

        try
        {
            var lease = await dataSourceManager.AcquireAsync(
                configuration,
                _resolutionOptions.CurrentValue.LocalDataSourceCacheValidity,
                cancellationToken);
            return new ResolvedTenantDatabase(lease);
        }
        catch (TenantDatabaseVersionConflictException)
        {
            logger.LogWarning(
                "Tenant configuration cache for {TenantCode} is stale. Refreshing from {ConfigurationSource}.",
                tenantCode,
                source);
            await TryRemoveCacheAsync(tenantCode, source, cancellationToken);

            var freshConfiguration = await GetSourceProvider(source).GetAsync(tenantCode, cancellationToken);
            if (freshConfiguration is null)
                throw new TenantDatabaseNotFoundException(tenantCode);

            await ValidateConfigurationAsync(freshConfiguration, tenantCode, cancellationToken);
            await TrySetCacheAsync(freshConfiguration, source, cancellationToken);
            var freshLease = await dataSourceManager.AcquireAsync(
                freshConfiguration,
                _resolutionOptions.CurrentValue.LocalDataSourceCacheValidity,
                cancellationToken);
            return new ResolvedTenantDatabase(freshLease);
        }
    }

    private async Task<TenantDatabaseConfiguration?> GetConfigurationAsync(
        string tenantCode,
        TenantConfigurationSource source,
        CancellationToken cancellationToken)
    {
        var cached = await TryGetCacheAsync(tenantCode, source, cancellationToken);
        if (cached is not null)
            return cached;

        var configuration = await GetSourceProvider(source).GetAsync(tenantCode, cancellationToken);
        if (configuration is not null)
            await TrySetCacheAsync(configuration, source, cancellationToken);
        return configuration;
    }

    private async Task<TenantDatabaseConfiguration?> TryGetCacheAsync(
        string tenantCode,
        TenantConfigurationSource source,
        CancellationToken cancellationToken)
    {
        try
        {
            return await cache.GetAsync(tenantCode, source, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogWarning(exception, "Redis lookup failed for tenant {TenantCode}; falling back to {ConfigurationSource}.", tenantCode, source);
            return null;
        }
    }

    private async Task TrySetCacheAsync(
        TenantDatabaseConfiguration configuration,
        TenantConfigurationSource source,
        CancellationToken cancellationToken)
    {
        try
        {
            await cache.SetAsync(configuration, source, _resolutionOptions.CurrentValue.RedisCacheExpiration, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogWarning(exception, "Could not write tenant configuration to Redis for {TenantCode}.", configuration.TenantCode);
        }
    }

    private async Task TryRemoveCacheAsync(
        string tenantCode,
        TenantConfigurationSource source,
        CancellationToken cancellationToken)
    {
        try
        {
            await cache.RemoveAsync(tenantCode, source, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogWarning(exception, "Could not remove tenant configuration from Redis for {TenantCode}.", tenantCode);
        }
    }

    private ITenantDatabaseConfigurationProvider GetSourceProvider(TenantConfigurationSource source) =>
        _providers.TryGetValue(source, out var provider)
            ? provider
            : throw new InvalidOperationException($"No provider is registered for tenant configuration source '{source}'.");

    private async Task ValidateConfigurationAsync(
        TenantDatabaseConfiguration configuration,
        string tenantCode,
        CancellationToken cancellationToken)
    {
        configuration.Validate();
        if (!string.Equals(configuration.TenantCode.Trim(), tenantCode, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Tenant configuration source returned data for a different tenant code.");

        if (!configuration.IsActive)
        {
            await dataSourceManager.RetireOlderThanAsync(tenantCode, configuration.Version, cancellationToken);
            throw new TenantDatabaseDisabledException(tenantCode);
        }
    }
}
