using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace ETC.Database.Infrastructure.Persistence;

/// <summary>
/// Used only by dotnet-ef tooling. Runtime requests use the tenant NpgsqlDataSource
/// supplied by CurrentTenantDatabase. Requiring an explicit environment variable
/// prevents accidentally applying tenant migrations to the Master catalog database.
/// </summary>
public sealed class AppDbContextDesignTimeFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("TENANT_MIGRATION_CONNECTION");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "Set TENANT_MIGRATION_CONNECTION to the connection string of exactly one tenant database before running dotnet-ef.");
        }

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(connectionString, npgsql =>
                npgsql.MigrationsAssembly(typeof(AppDbContext).Assembly.GetName().Name))
            .Options;

        return new AppDbContext(options);
    }
}
