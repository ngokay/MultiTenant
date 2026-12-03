using ETC.Database.Domain.Configurations;

namespace ETC.Database.Application.Models;

public sealed class TenantDatabaseResolutionOptions
{
    public bool UseVault { get; set; }
    public TimeSpan RedisCacheExpiration { get; set; } = TimeSpan.FromMinutes(2);
    public TimeSpan LocalDataSourceCacheValidity { get; set; } = TimeSpan.FromSeconds(60);

    public bool IsValid() =>
        RedisCacheExpiration > TimeSpan.Zero &&
        LocalDataSourceCacheValidity > TimeSpan.Zero;
}
