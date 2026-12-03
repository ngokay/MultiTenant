using System.Data.Common;
using ETC.Database.Application.Abstractions;
using ETC.Database.Application.Models;

namespace ETC.Database.Infrastructure.Tenancy;

public sealed class CurrentTenantDatabase : ICurrentTenantDatabase, ITenantDatabaseSessionInitializer, IAsyncDisposable
{
    private IDataSourceLease? _lease;

    public bool IsResolved => _lease is not null;
    public string? TenantCode => _lease?.TenantCode;
    public long? Version => _lease?.Version;
    public DbDataSource DataSource => _lease?.DataSource
        ?? throw new InvalidOperationException("Tenant database has not been resolved for this request.");

    public void Initialize(ResolvedTenantDatabase resolvedDatabase)
    {
        ArgumentNullException.ThrowIfNull(resolvedDatabase);
        if (_lease is not null)
            throw new InvalidOperationException("Tenant database is already initialized for this request.");
        _lease = resolvedDatabase.TransferLease();
    }

    public async ValueTask DisposeAsync()
    {
        var lease = Interlocked.Exchange(ref _lease, null);
        if (lease is not null)
            await lease.DisposeAsync();
    }
}
