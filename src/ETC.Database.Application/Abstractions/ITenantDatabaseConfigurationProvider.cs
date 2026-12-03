using ETC.Database.Domain.Configurations;

namespace ETC.Database.Application.Abstractions;

public interface ITenantDatabaseConfigurationProvider
{
    TenantConfigurationSource Source { get; }
    Task<TenantDatabaseConfiguration?> GetAsync(string tenantCode, CancellationToken cancellationToken);
}
