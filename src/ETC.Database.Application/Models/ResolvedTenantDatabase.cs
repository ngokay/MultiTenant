using ETC.Database.Application.Abstractions;

namespace ETC.Database.Application.Models;

public sealed class ResolvedTenantDatabase(IDataSourceLease lease) : IAsyncDisposable
{
    private IDataSourceLease? _lease = lease;

    public IDataSourceLease Lease => _lease ?? throw new ObjectDisposedException(nameof(ResolvedTenantDatabase));
    public string TenantCode => Lease.TenantCode;
    public long Version => Lease.Version;

    public IDataSourceLease TransferLease() =>
        Interlocked.Exchange(ref _lease, null) ?? throw new InvalidOperationException("Lease has already been transferred or disposed.");

    public async ValueTask DisposeAsync()
    {
        var leaseToDispose = Interlocked.Exchange(ref _lease, null);
        if (leaseToDispose is not null)
            await leaseToDispose.DisposeAsync();
    }
}
