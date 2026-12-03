using System.Text.Json;
using ETC.Database.Application.Abstractions;
using ETC.Database.Domain.Common;
using ETC.Database.Domain.Configurations;
using ETC.Database.Infrastructure.Configurations;
using Microsoft.Extensions.Options;
using StackExchange.Redis;

namespace ETC.Database.Infrastructure.Cache;

public sealed class RedisTenantDatabaseCache(
    IConnectionMultiplexer multiplexer,
    IOptions<DatabaseCoreOptions> options) : ITenantDatabaseCache
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly StackExchange.Redis.IDatabase _database = multiplexer.GetDatabase();
    private readonly string _keyPrefix = options.Value.RedisKeyPrefix.TrimEnd(':');

    public async Task<TenantDatabaseConfiguration?> GetAsync(string tenantCode, TenantConfigurationSource source, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var value = await _database.StringGetAsync(GetKey(tenantCode, source)).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        return value.IsNullOrEmpty ? null : JsonSerializer.Deserialize<TenantDatabaseConfiguration>((string)value!, JsonOptions);
    }

    public async Task SetAsync(TenantDatabaseConfiguration configuration, TenantConfigurationSource source, TimeSpan timeToLive, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var json = JsonSerializer.Serialize(configuration, JsonOptions);
        await _database.StringSetAsync(GetKey(configuration.TenantCode, source), json, timeToLive).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
    }

    public async Task RemoveAsync(string tenantCode, TenantConfigurationSource source, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await _database.KeyDeleteAsync(GetKey(tenantCode, source)).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
    }

    public static string CreateKey(string keyPrefix, string tenantCode, TenantConfigurationSource source) =>
        $"{keyPrefix.TrimEnd(':')}:{source.ToString().ToLowerInvariant()}:{TenantCodeNormalizer.Normalize(tenantCode)}";

    private RedisKey GetKey(string tenantCode, TenantConfigurationSource source) =>
        CreateKey(_keyPrefix, tenantCode, source);
}
