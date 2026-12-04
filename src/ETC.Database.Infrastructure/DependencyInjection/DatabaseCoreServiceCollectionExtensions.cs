using ETC.Database.Application.Abstractions;
using ETC.Database.Application.Models;
using ETC.Database.Application.Services;
using ETC.Database.Infrastructure.Cache;
using ETC.Database.Infrastructure.Catalog;
using ETC.Database.Infrastructure.Configurations;
using ETC.Database.Infrastructure.Health;
using ETC.Database.Infrastructure.Http;
using ETC.Database.Infrastructure.Tenancy;
using ETC.Database.Infrastructure.Vault;
using ETC.Database.Vault;
using ETC.Database.Domain.Configurations;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Npgsql;

namespace ETC.Database.Infrastructure.DependencyInjection;

public static class DatabaseCoreServiceCollectionExtensions
{
    public static IServiceCollection AddTenantDatabaseCore(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<DatabaseCoreOptions>()
            .Bind(configuration.GetSection("DatabaseCore"))
            .Validate(static options => options.IsValid(), "DatabaseCore configuration is invalid.")
            .ValidateOnStart();

        services.AddOptions<TenantDatabaseResolutionOptions>()
            .Bind(configuration.GetSection("TenantDatabaseResolution"))
            .Validate(options => options.IsValid() && IsSelectedConfigurationSourceValid(options.UseVault, configuration),
                "TenantDatabaseResolution configuration is invalid for the selected tenant configuration source.")
            .ValidateOnStart();

        services.AddSingleton<IRedisConnectionAccessor, RedisConnectionAccessor>();

        services.AddSingleton<ITenantDatabaseCache, RedisTenantDatabaseCache>();
        services.AddSingleton<ITenantDatabaseConfigurationProvider, MasterTenantDatabaseRepository>();
        var vaultOptions = configuration.GetSection("DatabaseCore:Vault").Get<VaultClientOptions>() ?? new VaultClientOptions();
        services.AddVaultSharpSecretReader(vaultOptions);
        services.AddSingleton<ITenantDatabaseConfigurationProvider, VaultTenantDatabaseRepository>();
        services.AddSingleton<ITenantDataSourceManager, TenantDataSourceCacheManager>();
        services.AddSingleton<ITenantDatabaseResolutionService, TenantDatabaseResolutionService>();

        services.AddScoped<CurrentTenantDatabase>();
        services.AddScoped<ICurrentTenantDatabase>(sp => sp.GetRequiredService<CurrentTenantDatabase>());
        services.AddScoped<ITenantDatabaseSessionInitializer>(sp => sp.GetRequiredService<CurrentTenantDatabase>());

        services.AddHostedService<TenantDataSourceEvictionService>();
        services.AddHostedService<TenantDatabaseHealthMonitor>();
        services.AddHealthChecks().AddCheck<TenantDatabaseCoreHealthCheck>("tenant-database-core", tags: ["ready"]);
        return services;
    }

    private static bool IsSelectedConfigurationSourceValid(bool useVault, IConfiguration configuration)
    {
        var databaseOptions = new DatabaseCoreOptions();
        configuration.GetSection("DatabaseCore").Bind(databaseOptions);

        return useVault
            ? databaseOptions.Vault.IsValid()
            : !string.IsNullOrWhiteSpace(databaseOptions.MasterConnectionString);
    }

    public static IServiceCollection AddTenantDbContext<TContext>(this IServiceCollection services)
        where TContext : DbContext, IApplicationDbContext
    {
        services.AddDbContext<TContext>((serviceProvider, dbOptions) =>
        {
            var currentTenant = serviceProvider.GetRequiredService<CurrentTenantDatabase>();
            var databaseOptions = serviceProvider.GetRequiredService<IOptionsMonitor<DatabaseCoreOptions>>().CurrentValue;
            dbOptions.UseNpgsql(currentTenant.DataSource, npgsql =>
            {
                npgsql.CommandTimeout(databaseOptions.CommandTimeoutSeconds);
                npgsql.MigrationsAssembly(typeof(TContext).Assembly.GetName().Name);
            });
        });
        services.AddScoped<IApplicationDbContext>(serviceProvider =>
            serviceProvider.GetRequiredService<TContext>());
        return services;
    }

    /// <summary>
    /// Registers <see cref="IHttpClientFactory"/> and the shared <see cref="IHttpClientService"/> singleton.
    /// </summary>
    public static IServiceCollection AddCommonHttpClient(this IServiceCollection services)
    {
        services.AddHttpClient();
        services.TryAddSingleton<IHttpClientService, HttpClientService>();
        return services;
    }
}
