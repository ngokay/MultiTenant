using ETC.Database.Application.Abstractions;
using ETC.Database.Domain.Configurations;
using ETC.Database.Infrastructure.Configurations;
using Npgsql;
using NpgsqlTypes;
using Microsoft.Extensions.Options;

namespace ETC.Database.Infrastructure.Catalog;

public sealed class MasterTenantDatabaseRepository : ITenantDatabaseConfigurationProvider, IAsyncDisposable
{
    public TenantConfigurationSource Source => TenantConfigurationSource.Database;

    private readonly Lazy<NpgsqlDataSource> _dataSource;

    public MasterTenantDatabaseRepository(IOptions<DatabaseCoreOptions> options)
    {
        var connectionString = options.Value.MasterConnectionString;
        var connectionTimeoutSeconds = options.Value.ConnectionTimeoutSeconds;
        _dataSource = new Lazy<NpgsqlDataSource>(() =>
        {
            var connectionBuilder = new NpgsqlConnectionStringBuilder(connectionString)
            {
                Pooling = true,
                MinPoolSize = 1,
                MaxPoolSize = 10,
                Timeout = connectionTimeoutSeconds
            };
            return new NpgsqlDataSourceBuilder(connectionBuilder.ConnectionString).Build();
        }, LazyThreadSafetyMode.ExecutionAndPublication);
    }

    public async Task<TenantDatabaseConfiguration?> GetAsync(string tenantCode, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT tenant_code, connection_string, version, is_active, updated_at
            FROM tenant_database_catalog
            WHERE tenant_code = @tenant_code
            LIMIT 1;
            """;

        await using var connection = await _dataSource.Value.OpenConnectionAsync(cancellationToken);
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.Add("tenant_code", NpgsqlDbType.Varchar).Value = tenantCode;

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
            return null;

        return new TenantDatabaseConfiguration(
            reader.GetString(0),
            reader.GetString(1),
            reader.GetInt64(2),
            reader.GetBoolean(3),
            reader.GetFieldValue<DateTimeOffset>(4));
    }

    public ValueTask DisposeAsync() => _dataSource.IsValueCreated
        ? _dataSource.Value.DisposeAsync()
        : ValueTask.CompletedTask;
}
