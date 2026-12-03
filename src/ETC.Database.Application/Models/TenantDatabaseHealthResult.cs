namespace ETC.Database.Application.Models;

public sealed record TenantDatabaseHealthResult(
    string TenantCode,
    long Version,
    bool IsHealthy,
    DateTimeOffset CheckedAt,
    string? Error = null);
