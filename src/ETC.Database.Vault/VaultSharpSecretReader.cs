using VaultSharp;
using VaultSharp.V1.AuthMethods.Token;

namespace ETC.Database.Vault;

internal sealed class VaultSharpSecretReader : IVaultSecretReader
{
    private readonly VaultClientOptions _options;
    private readonly Lazy<IVaultClient> _client;

    public VaultSharpSecretReader(VaultClientOptions options)
    {
        _options = options;
        _client = new Lazy<IVaultClient>(CreateClient, LazyThreadSafetyMode.ExecutionAndPublication);
    }

    public async Task<T?> ReadTenantSecretAsync<T>(
        string secretPath,
        CancellationToken cancellationToken)
        where T : class
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(secretPath);
        cancellationToken.ThrowIfCancellationRequested();

        try
        {
            var secret = await _client.Value.V1.Secrets.KeyValue.V2.ReadSecretAsync<T>(
                path: secretPath,
                mountPoint: _options.KvMount).WaitAsync(cancellationToken);
            return secret.Data.Data;
        }
        catch (VaultSharp.Core.VaultApiException exception) when (exception.HttpStatusCode == System.Net.HttpStatusCode.NotFound)
        {
            return null;
        }
    }

    private IVaultClient CreateClient()
    {
        if (!_options.IsValid())
            throw new InvalidOperationException("Vault configuration is invalid.");

        var authMethod = new TokenAuthMethodInfo(_options.Token);
        return new VaultClient(new VaultClientSettings(_options.Address.TrimEnd('/'), authMethod));
    }

}
