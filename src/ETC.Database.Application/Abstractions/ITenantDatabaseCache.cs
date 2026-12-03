using ETC.Database.Domain.Configurations;

namespace ETC.Database.Application.Abstractions;

public interface ITenantDatabaseCache
{
    Task<TenantDatabaseConfiguration?> GetAsync(string tenantCode, TenantConfigurationSource source, CancellationToken cancellationToken);
    Task SetAsync(TenantDatabaseConfiguration configuration, TenantConfigurationSource source, TimeSpan timeToLive, CancellationToken cancellationToken);
    Task RemoveAsync(string tenantCode, TenantConfigurationSource source, CancellationToken cancellationToken);
}
