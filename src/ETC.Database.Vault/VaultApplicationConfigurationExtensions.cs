using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using System.Text.Json;

namespace ETC.Database.Vault;

public static class VaultApplicationConfigurationExtensions
{
    /// <summary>Loads the DatabaseCore section from KV v2 before startup and registers periodic hot reload.</summary>
    public static async Task<VaultApplicationConfigurationProvider<TConfiguration>> AddVaultApplicationConfigurationAsync<TConfiguration>(
        this IConfigurationManager configuration,
        IServiceCollection services,
        VaultClientOptions clientOptions,
        string secretPath,
        TimeSpan refreshInterval,
        Func<TConfiguration, bool> isValid,
        CancellationToken cancellationToken = default)
        where TConfiguration : class
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(clientOptions);
        ArgumentNullException.ThrowIfNull(isValid);
        ArgumentException.ThrowIfNullOrWhiteSpace(secretPath);
        if (refreshInterval <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(refreshInterval));
        if (!clientOptions.IsValid())
            throw new InvalidOperationException("Vault bootstrap settings are invalid. Configure Vault address and token outside Vault.");

        var reader = new VaultSharpSecretReader(clientOptions);
        var loadedConfiguration = await ReadConfigurationAsync<TConfiguration>(reader, secretPath, cancellationToken);
        if (loadedConfiguration is null || !isValid(loadedConfiguration))
            throw new InvalidOperationException($"Vault application configuration is missing or invalid at '{secretPath}'.");

        var provider = new VaultApplicationConfigurationProvider<TConfiguration>();
        provider.Replace(loadedConfiguration);
        configuration.Sources.Add(provider);

        services.TryAddSingleton(clientOptions);
        services.TryAddSingleton<IVaultSecretReader>(reader);
        services.AddSingleton(provider);
        services.AddSingleton(new VaultApplicationConfigurationRefreshOptions<TConfiguration>(secretPath, refreshInterval, isValid));
        services.AddHostedService<VaultApplicationConfigurationRefreshService<TConfiguration>>();
        return provider;
    }

    internal static async Task<TConfiguration?> ReadConfigurationAsync<TConfiguration>(
        IVaultSecretReader reader,
        string secretPath,
        CancellationToken cancellationToken)
        where TConfiguration : class
    {
        var data = await reader.ReadTenantSecretAsync<Dictionary<string, JsonElement>>(secretPath, cancellationToken);
        if (data is null)
            return null;

        var configurationValue = data.FirstOrDefault(pair =>
            pair.Key.Equals("DatabaseCore", StringComparison.OrdinalIgnoreCase));

        // Support both a secret whose data is directly the DatabaseCore object and a secret
        // with a single DatabaseCore field containing either a JSON object or JSON text.
        var json = configurationValue.Key is null
            ? JsonSerializer.Serialize(data)
            : configurationValue.Value.ValueKind switch
        {
            JsonValueKind.String => configurationValue.Value.GetString(),
            JsonValueKind.Object => configurationValue.Value.GetRawText(),
            _ => null
        };
        if (string.IsNullOrWhiteSpace(json))
            return null;

        return JsonSerializer.Deserialize<TConfiguration>(json, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        });
    }
}
