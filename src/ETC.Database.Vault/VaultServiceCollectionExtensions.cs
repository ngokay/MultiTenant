using Microsoft.Extensions.DependencyInjection;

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
        services.AddSingleton(options);
        services.AddSingleton<IVaultSecretReader, VaultSharpSecretReader>();
        return services;
    }
}
