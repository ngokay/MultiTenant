using ETC.Database.Application.Models;

namespace ETC.Database.Application.Abstractions;

public interface ITenantDatabaseResolutionService
{
    Task<ResolvedTenantDatabase> ResolveAsync(string tenantCode, CancellationToken cancellationToken);
}
