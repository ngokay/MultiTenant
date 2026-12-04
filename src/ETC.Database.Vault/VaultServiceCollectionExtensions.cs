using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace ETC.Database.Vault;

public static class VaultServiceCollectionExtensions
{
    /// <summary>Registers a singleton VaultSharp client reader using token authentication.</summary>
    public static IServiceCollection AddVaultSharpSecretReader(
        this IServiceCollection services,
        VaultClientOptions options)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(options);
        services.TryAddSingleton(options);
        services.TryAddSingleton<IVaultSecretReader, VaultSharpSecretReader>();
        return services;
    }
}
