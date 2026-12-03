namespace ETC.Database.Domain.Exceptions;

public sealed class TenantDatabaseNotFoundException(string tenantCode)
    : Exception($"No database configuration was found for tenant '{tenantCode}'.")
{
    public string TenantCode { get; } = tenantCode;
}

public sealed class TenantDatabaseDisabledException(string tenantCode)
    : Exception($"Database access is disabled for tenant '{tenantCode}'.")
{
    public string TenantCode { get; } = tenantCode;
}

public sealed class TenantDatabaseVersionConflictException(string tenantCode, long currentVersion, long requestedVersion)
    : Exception($"Tenant '{tenantCode}' has local version {currentVersion}, but version {requestedVersion} was requested.")
{
    public string TenantCode { get; } = tenantCode;
    public long CurrentVersion { get; } = currentVersion;
    public long RequestedVersion { get; } = requestedVersion;
}

public sealed class DataSourceCapacityExceededException(int maximumDataSources, TimeSpan waitTimeout)
    : Exception($"Could not acquire a tenant data source within {waitTimeout}. Capacity is {maximumDataSources} data sources.")
{
    public int MaximumDataSources { get; } = maximumDataSources;
    public TimeSpan WaitTimeout { get; } = waitTimeout;
}
