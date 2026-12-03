using System.Text.Json;
using System.Text.Json.Serialization;
using ETC.Database.Application.Abstractions;
using ETC.Database.Domain.Configurations;
using ETC.Database.Infrastructure.Configurations;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ETC.Database.Infrastructure.Vault;

/// <summary>Reads tenant connection metadata from a HashiCorp Vault KV v2 secret.</summary>
public sealed class VaultTenantDatabaseRepository(
    IHttpClientService httpClientService,
    IOptionsMonitor<DatabaseCoreOptions> options,
    ILogger<VaultTenantDatabaseRepository> logger) : ITenantDatabaseConfigurationProvider
{
    private static readonly JsonSerializerOptions SecretJsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        NumberHandling = JsonNumberHandling.AllowReadingFromString,
        Converters = { new StringBooleanJsonConverter() }
    };

    public const string HttpClientName = nameof(VaultTenantDatabaseRepository);

    public TenantConfigurationSource Source => TenantConfigurationSource.Vault;

    public async Task<TenantDatabaseConfiguration?> GetAsync(
        string tenantCode,
        CancellationToken cancellationToken)
    {
        var vault = options.CurrentValue.Vault;
        if (!vault.IsValid())
            throw new InvalidOperationException("Vault configuration is invalid.");

        var address = vault.Address.TrimEnd('/');
        var mountPath = EscapePath(vault.KvMount);
        var secretPath = EscapePath($"/{tenantCode}");
        var vaultSecretPath = $"{mountPath}/data/{secretPath}";
        var requestUri = $"{address}/v1/{vaultSecretPath}";

        logger.LogDebug(
            "Fetching Vault tenant database configuration for {TenantCode} at path {VaultPath}.",
            tenantCode,
            vaultSecretPath);

        using var request = new HttpRequestMessage(HttpMethod.Get, requestUri);
        request.Headers.TryAddWithoutValidation("X-Vault-Token", vault.Token);

        using var response = await httpClientService.SendAsync(
            request,
            HttpClientName,
            HttpCompletionOption.ResponseHeadersRead,
            cancellationToken);

        if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            logger.LogWarning(
                "Vault secret for tenant {TenantCode} was not found at path {VaultPath}.",
                tenantCode,
                vaultSecretPath);
            return null;
        }

        response.EnsureSuccessStatusCode();

        var responseContent = await response.Content.ReadAsStringAsync(cancellationToken);
        var vaultResponse = JsonSerializer.Deserialize<VaultKvResponse>(responseContent, SecretJsonOptions);
        var configuration = vaultResponse?.Data?.Data;
        if (configuration is null || string.IsNullOrWhiteSpace(configuration.ConnectionString))
        {
            logger.LogError(
                "Vault tenant secret for {TenantCode} at path {VaultPath} is missing connectionString.",
                tenantCode,
                vaultSecretPath);
            throw new InvalidOperationException("Vault tenant secret must include connectionString.");
        }

        if (configuration.Version < 1)
        {
            logger.LogError(
                "Vault tenant secret for {TenantCode} at path {VaultPath} has invalid version.",
                tenantCode,
                vaultSecretPath);
            throw new InvalidOperationException("Vault tenant secret must include a positive version.");
        }

        configuration = configuration with
        {
            TenantCode = string.IsNullOrWhiteSpace(configuration.TenantCode) ? tenantCode : configuration.TenantCode,
            UpdatedAt = configuration.UpdatedAt == default ? DateTimeOffset.UtcNow : configuration.UpdatedAt
        };

        logger.LogDebug(
            "Loaded Vault configuration for tenant {TenantCode} (version {Version}, active: {IsActive}).",
            configuration.TenantCode,
            configuration.Version,
            configuration.IsActive);

        return configuration;
    }

    private static string EscapePath(string path) =>
        string.Join('/', path.Split('/', StringSplitOptions.RemoveEmptyEntries).Select(Uri.EscapeDataString));

    private sealed record VaultKvResponse(VaultKvData? Data);

    private sealed record VaultKvData(TenantDatabaseConfiguration? Data);

    private sealed class StringBooleanJsonConverter : JsonConverter<bool>
    {
        public override bool Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            if (reader.TokenType is JsonTokenType.True or JsonTokenType.False)
                return reader.GetBoolean();

            if (reader.TokenType == JsonTokenType.String &&
                bool.TryParse(reader.GetString(), out var value))
                return value;

            throw new JsonException("Vault isActive must be a boolean or a boolean string.");
        }

        public override void Write(Utf8JsonWriter writer, bool value, JsonSerializerOptions options) =>
            writer.WriteBooleanValue(value);
    }
}
