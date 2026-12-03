namespace ETC.Database.Application.Abstractions;

public interface ICurrentTenantDatabase
{
    bool IsResolved { get; }
    string? TenantCode { get; }
    long? Version { get; }
}
