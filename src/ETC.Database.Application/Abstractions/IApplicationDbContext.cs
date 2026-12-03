using ETC.Database.Domain.Customers;
using ETC.Database.Domain.Invoices;
using Microsoft.EntityFrameworkCore;

namespace ETC.Database.Application.Abstractions;

/// <summary>
/// Persistence port used by Application handlers. The implementation is tenant-scoped
/// and is resolved only after TenantDatabaseMiddleware initializes the current tenant.
/// </summary>
public interface IApplicationDbContext
{
    DbSet<Customer> Customers { get; }
    DbSet<Invoice> Invoices { get; }
    DbSet<InvoiceDetail> InvoiceDetails { get; }
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
