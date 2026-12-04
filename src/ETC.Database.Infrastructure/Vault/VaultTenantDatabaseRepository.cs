using ETC.Database.Application.Abstractions;
using ETC.Database.Domain.Configurations;
using ETC.Database.Infrastructure.Configurations;
using ETC.Database.Vault;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ETC.Database.Infrastructure.Vault;

/// <summary>Adapts the Vault class library to the tenant configuration provider contract.</summary>
public sealed class VaultTenantDatabaseRepository(
    IVaultSecretReader secretReader,
    IOptionsMonitor<DatabaseCoreOptions> options,
    ILogger<VaultTenantDatabaseRepository> logger) : ITenantDatabaseConfigurationProvider
{
    public TenantConfigurationSource Source => TenantConfigurationSource.Vault;

    public async Task<TenantDatabaseConfiguration?> GetAsync(
        string tenantCode,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantCode);

        var vault = options.CurrentValue.Vault;
        var secretPath = BuildSecretPath(vault.PathPrefix, tenantCode);
        logger.LogDebug("Fetching Vault tenant database configuration for {TenantCode} at path {VaultPath}.", tenantCode, secretPath);

        var secret = await secretReader.ReadTenantSecretAsync<TenantDatabaseVaultSecret>(secretPath, cancellationToken);
        if (secret is null)
        {
            logger.LogWarning("Vault secret for tenant {TenantCode} was not found at path {VaultPath}.", tenantCode, secretPath);
            return null;
        }

        if (string.IsNullOrWhiteSpace(secret.ConnectionString))
            throw new InvalidOperationException("Vault tenant secret must include connectionString.");
        if (secret.Version < 1)
            throw new InvalidOperationException("Vault tenant secret must include a positive version.");

        var resolvedTenantCode = string.IsNullOrWhiteSpace(secret.TenantCode) ? tenantCode : secret.TenantCode;
        if (!string.Equals(resolvedTenantCode, tenantCode, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Vault tenant secret belongs to a different tenant code.");

        var configuration = new TenantDatabaseConfiguration(
            resolvedTenantCode,
            secret.ConnectionString,
            secret.Version,
            secret.IsActive,
            secret.UpdatedAt ?? DateTimeOffset.UtcNow);

        logger.LogDebug(
            "Loaded Vault configuration for tenant {TenantCode} (version {Version}, active: {IsActive}).",
            configuration.TenantCode,
            configuration.Version,
            configuration.IsActive);

        return configuration;
    }

    private static string BuildSecretPath(string pathPrefix, string tenantCode)
    {
        var prefixSegments = string.IsNullOrWhiteSpace(pathPrefix)
            ? Array.Empty<string>()
            : pathPrefix.Split('/', StringSplitOptions.RemoveEmptyEntries);
        var segments = prefixSegments.Append(tenantCode);

        if (segments.Any(segment => segment is "." or ".." || segment.Contains('/')))
            throw new InvalidOperationException("Vault secret path contains an invalid segment.");

        return string.Join('/', segments);
    }
}
