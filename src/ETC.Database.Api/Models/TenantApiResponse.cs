namespace ETC.Database.Api.Models;

/// <summary>Standard tenant-aware API response envelope.</summary>
public sealed record TenantApiResponse<T>(
    string? TenantCode,
    long? DatabaseVersion,
    T Data);

/// <summary>Standard paginated tenant-aware API response envelope.</summary>
public sealed record PagedTenantApiResponse<T>(
    string? TenantCode,
    long? DatabaseVersion,
    int Page,
    int PageSize,
    T Data);
