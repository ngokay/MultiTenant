using ETC.Database.Application.Abstractions;
using ETC.Database.Domain.Customers;
using ETC.Database.Domain.Invoices;
using Microsoft.EntityFrameworkCore;

namespace ETC.Database.Infrastructure.Persistence;

/// <summary>
/// A request-scoped EF Core context. Its DbDataSource is selected by
/// TenantDatabaseMiddleware before application handlers are dispatched.
/// Do not register this context with AddDbContextPool: options/data source differ by tenant.
/// </summary>
public sealed class AppDbContext(DbContextOptions<AppDbContext> options)
    : DbContext(options), IApplicationDbContext
{
    public DbSet<Customer> Customers => Set<Customer>();

    public DbSet<Invoice> Invoices => Set<Invoice>();

    public DbSet<InvoiceDetail> InvoiceDetails => Set<InvoiceDetail>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
        base.OnModelCreating(modelBuilder);
    }
}
