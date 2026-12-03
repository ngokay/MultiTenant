using ETC.Database.Application.Models;

namespace ETC.Database.Application.Abstractions;

public interface ITenantDatabaseSessionInitializer
{
    void Initialize(ResolvedTenantDatabase resolvedDatabase);
}
