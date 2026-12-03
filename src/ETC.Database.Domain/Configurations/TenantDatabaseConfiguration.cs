namespace ETC.Database.Domain.Configurations;

public sealed record TenantDatabaseConfiguration(
    string TenantCode,
    string ConnectionString,
    long Version,
    bool IsActive,
    DateTimeOffset UpdatedAt)
{
    public TenantDatabaseConfiguration Validate()
    {
        if (string.IsNullOrWhiteSpace(TenantCode))
            throw new ArgumentException("TenantCode is required.", nameof(TenantCode));
        if (string.IsNullOrWhiteSpace(ConnectionString))
            throw new ArgumentException("ConnectionString is required.", nameof(ConnectionString));
        if (Version < 1)
            throw new ArgumentOutOfRangeException(nameof(Version), "Version must be greater than zero.");
        return this;
    }
}
