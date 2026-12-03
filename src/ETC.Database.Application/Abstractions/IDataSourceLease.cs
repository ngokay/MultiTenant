using System.Data.Common;

namespace ETC.Database.Application.Abstractions;

public interface IDataSourceLease : IAsyncDisposable
{
    string TenantCode { get; }
    long Version { get; }
    DbDataSource DataSource { get; }
}
