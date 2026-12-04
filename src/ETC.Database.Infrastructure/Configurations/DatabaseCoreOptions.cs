using Npgsql;
using StackExchange.Redis;

namespace ETC.Database.Infrastructure.Configurations;

public sealed class DatabaseCoreOptions
{
    public VaultConfigurationOptions Vault { get; set; } = new();
    public string RedisConnectionString { get; set; } = "localhost:6379,abortConnect=false";
    public string RedisKeyPrefix { get; set; } = "etc:tenant:database";
    public string MasterConnectionString { get; set; } = string.Empty;
    public int MaximumDataSources { get; set; } = 100;
    public int MaximumPoolSize { get; set; } = 30;
    public int MinimumPoolSize { get; set; } = 0;
    public int ConnectionTimeoutSeconds { get; set; } = 15;
    public int CommandTimeoutSeconds { get; set; } = 30;
    public TimeSpan IdleTimeout { get; set; } = TimeSpan.FromMinutes(10);
    public TimeSpan EvictionInterval { get; set; } = TimeSpan.FromMinutes(1);
    public TimeSpan CapacityWaitTimeout { get; set; } = TimeSpan.FromSeconds(5);
    public TimeSpan HealthCheckInterval { get; set; } = TimeSpan.FromMinutes(1);
    public int HealthCheckConcurrency { get; set; } = 10;
    public int RedisConnectTimeoutMilliseconds { get; set; } = 3000;

    public bool IsValid() =>
        !string.IsNullOrWhiteSpace(RedisConnectionString) &&
        !string.IsNullOrWhiteSpace(RedisKeyPrefix) &&
        (!string.IsNullOrWhiteSpace(MasterConnectionString) || Vault.IsValid()) &&
        Vault.IsValidWhenConfigured() &&
        AreConnectionStringsValid() &&
        MaximumDataSources > 0 && MaximumPoolSize > 0 &&
        MinimumPoolSize >= 0 && MinimumPoolSize <= MaximumPoolSize &&
        ConnectionTimeoutSeconds > 0 && CommandTimeoutSeconds > 0 &&
        IdleTimeout > TimeSpan.Zero && EvictionInterval > TimeSpan.Zero &&
        CapacityWaitTimeout > TimeSpan.Zero && HealthCheckInterval > TimeSpan.Zero &&
        HealthCheckConcurrency > 0 && RedisConnectTimeoutMilliseconds > 0;

    private bool AreConnectionStringsValid()
    {
        try
        {
            _ = ConfigurationOptions.Parse(RedisConnectionString);
            if (!string.IsNullOrWhiteSpace(MasterConnectionString))
                _ = new NpgsqlConnectionStringBuilder(MasterConnectionString);
            return true;
        }
        catch
        {
            return false;
        }
    }
}

public sealed class VaultConfigurationOptions
{
    public string Address { get; set; } = string.Empty;
    public string Token { get; set; } = string.Empty;
    public string KvMount { get; set; } = "secret";
    public string PathPrefix { get; set; } = string.Empty;

    public bool IsValid() =>
        Uri.TryCreate(Address, UriKind.Absolute, out var address) &&
        (address.Scheme == Uri.UriSchemeHttps || (address.IsLoopback && address.Scheme == Uri.UriSchemeHttp)) &&
        !string.IsNullOrWhiteSpace(Token) &&
        IsValidPath(KvMount) &&
        (string.IsNullOrWhiteSpace(PathPrefix) || IsValidPath(PathPrefix));

    public bool IsValidWhenConfigured() =>
        string.IsNullOrWhiteSpace(Address) && string.IsNullOrWhiteSpace(Token) || IsValid();

    private static bool IsValidPath(string value) =>
        !string.IsNullOrWhiteSpace(value) &&
        value.Split('/', StringSplitOptions.RemoveEmptyEntries)
            .All(segment => segment is not ("." or ".."));
}
