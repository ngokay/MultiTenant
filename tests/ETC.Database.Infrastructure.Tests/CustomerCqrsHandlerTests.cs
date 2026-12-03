using Xunit;
using ETC.Database.Application.Abstractions;
using ETC.Database.Application.Customers.Commands;
using ETC.Database.Application.Customers.Queries;
using ETC.Database.Domain.Customers;
using Microsoft.EntityFrameworkCore;
using ETC.Database.Domain.Invoices;

namespace ETC.Database.Infrastructure.Tests;

public sealed class CustomerCqrsHandlerTests
{
    [Fact]
    public async Task CreateCustomerCommand_ShouldPersistCustomer_AndReturnDto()
    {
        await using var dbContext = CreateDbContext();
        var handler = new CreateCustomerCommandHandler(dbContext);

        var result = await handler.Handle(
            new CreateCustomerCommand("  CQRS Customer  "),
            CancellationToken.None);

        Assert.NotEqual(Guid.Empty, result.Id);
        Assert.Equal("CQRS Customer", result.Name);
        Assert.Single(await dbContext.Customers.ToListAsync());
    }

    [Fact]
    public async Task GetCustomersQuery_ShouldReturnCustomersOrderedByName()
    {
        await using var dbContext = CreateDbContext();
        dbContext.Customers.AddRange(
            new Customer("Zebra"),
            new Customer("Alpha"));
        await dbContext.SaveChangesAsync();

        var handler = new GetCustomersQueryHandler(dbContext);
        var result = await handler.Handle(new GetCustomersQuery(), CancellationToken.None);

        Assert.Equal(new[] { "Alpha", "Zebra" }, result.Select(customer => customer.Name));
    }

    [Fact]
    public async Task GetCustomersQuery_ShouldRespectPaginationParameters()
    {
        await using var dbContext = CreateDbContext();
        dbContext.Customers.AddRange(
            new Customer("Charlie"),
            new Customer("Alpha"),
            new Customer("Bravo"));
        await dbContext.SaveChangesAsync();

        var handler = new GetCustomersQueryHandler(dbContext);
        var result = await handler.Handle(new GetCustomersQuery(Page: 2, PageSize: 1), CancellationToken.None);

        Assert.Single(result);
        Assert.Equal("Bravo", result[0].Name);
    }

    [Fact]
    public async Task GetCustomerByIdQuery_ShouldReturnNull_WhenCustomerDoesNotExist()
    {
        await using var dbContext = CreateDbContext();
        var handler = new GetCustomerByIdQueryHandler(dbContext);

        var result = await handler.Handle(
            new GetCustomerByIdQuery(Guid.NewGuid()),
            CancellationToken.None);

        Assert.Null(result);
    }

    [Fact]
    public void AppDbContext_ShouldUseExpectedTenantTableAndColumnNames()
    {
        var options = new DbContextOptionsBuilder<ETC.Database.Infrastructure.Persistence.AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;

        using var dbContext = new ETC.Database.Infrastructure.Persistence.AppDbContext(options);
        var entityType = dbContext.Model.FindEntityType(typeof(Customer));

        Assert.NotNull(entityType);
        Assert.Equal("customers", entityType!.GetTableName());

        var table = Microsoft.EntityFrameworkCore.Metadata.StoreObjectIdentifier.Table("customers", null);
        Assert.Equal("id", entityType.FindProperty(nameof(Customer.Id))!.GetColumnName(table));
        Assert.Equal("name", entityType.FindProperty(nameof(Customer.Name))!.GetColumnName(table));
        Assert.Equal("created_at", entityType.FindProperty(nameof(Customer.CreatedAt))!.GetColumnName(table));
    }

    private static TestAppDbContext CreateDbContext()
    {
        var options = new DbContextOptionsBuilder<TestAppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;

        return new TestAppDbContext(options);
    }

    private sealed class TestAppDbContext(DbContextOptions<TestAppDbContext> options)
        : DbContext(options), IApplicationDbContext
    {
        public DbSet<Customer> Customers => Set<Customer>();

        public DbSet<Invoice> Invoices => Set<Invoice>();

        public DbSet<InvoiceDetail> InvoiceDetails => Set<InvoiceDetail>();
    }
}
