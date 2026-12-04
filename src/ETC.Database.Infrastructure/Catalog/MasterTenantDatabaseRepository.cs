using ETC.Database.Application.Abstractions;
using ETC.Database.Domain.Configurations;
using ETC.Database.Infrastructure.Configurations;
using Npgsql;
using NpgsqlTypes;
using Microsoft.Extensions.Options;

namespace ETC.Database.Infrastructure.Catalog;

public sealed class MasterTenantDatabaseRepository : ITenantDatabaseConfigurationProvider, IAsyncDisposable
{
    private const string Sql = """
        SELECT tenant_code, connection_string, version, is_active, updated_at
        FROM tenant_database_catalog
        WHERE tenant_code = @tenant_code
        LIMIT 1;
        """;

    private readonly object _gate = new();
    private readonly IOptionsMonitor<DatabaseCoreOptions> _options;
    private readonly HashSet<DataSourceHolder> _sources = [];
    private DataSourceHolder? _current;
    private bool _disposed;

    public MasterTenantDatabaseRepository(IOptionsMonitor<DatabaseCoreOptions> options) => _options = options;

    public TenantConfigurationSource Source => TenantConfigurationSource.Database;

    public async Task<TenantDatabaseConfiguration?> GetAsync(string tenantCode, CancellationToken cancellationToken)
    {
        var holder = AcquireDataSource(out var retiredSource);
        if (retiredSource is not null)
            await retiredSource.DisposeAsync();
        try
        {
            await using var connection = await holder.DataSource.OpenConnectionAsync(cancellationToken);
            await using var command = new NpgsqlCommand(Sql, connection);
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
        finally
        {
            await ReleaseDataSourceAsync(holder);
        }
    }

    private DataSourceHolder AcquireDataSource(out NpgsqlDataSource? retiredSource)
    {
        retiredSource = null;
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            var options = _options.CurrentValue;
            var connectionString = options.MasterConnectionString;
            if (_current is null ||
                !string.Equals(_current.ConnectionString, connectionString, StringComparison.Ordinal) ||
                _current.TimeoutSeconds != options.ConnectionTimeoutSeconds)
            {
                var builder = new NpgsqlConnectionStringBuilder(connectionString)
                {
                    Pooling = true,
                    MinPoolSize = 1,
                    MaxPoolSize = 10,
                    Timeout = options.ConnectionTimeoutSeconds
                };
                var next = new DataSourceHolder(connectionString, options.ConnectionTimeoutSeconds, new NpgsqlDataSourceBuilder(builder.ConnectionString).Build());
                _sources.Add(next);
                if (_current is not null)
                {
                    _current.Retired = true;
                    if (_current.LeaseCount == 0 && _sources.Remove(_current))
                        retiredSource = _current.DataSource;
                }
                _current = next;
            }

            _current.LeaseCount++;
            return _current;
        }
    }

    private async ValueTask ReleaseDataSourceAsync(DataSourceHolder holder)
    {
        NpgsqlDataSource? dispose = null;
        lock (_gate)
        {
            holder.LeaseCount--;
            if (holder.Retired && holder.LeaseCount == 0 && _sources.Remove(holder))
                dispose = holder.DataSource;
        }

        if (dispose is not null)
            await dispose.DisposeAsync();
    }

    public async ValueTask DisposeAsync()
    {
        List<NpgsqlDataSource> dispose;
        lock (_gate)
        {
            if (_disposed)
                return;
            _disposed = true;
            _current = null;
            dispose = [];
            foreach (var holder in _sources.ToArray())
            {
                holder.Retired = true;
                if (holder.LeaseCount == 0 && _sources.Remove(holder))
                    dispose.Add(holder.DataSource);
            }
        }

        foreach (var dataSource in dispose)
            await dataSource.DisposeAsync();
    }

    private sealed class DataSourceHolder(string connectionString, int timeoutSeconds, NpgsqlDataSource dataSource)
    {
        public string ConnectionString { get; } = connectionString;
        public int TimeoutSeconds { get; } = timeoutSeconds;
        public NpgsqlDataSource DataSource { get; } = dataSource;
        public int LeaseCount { get; set; }
        public bool Retired { get; set; }
    }
}
