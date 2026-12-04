namespace ETC.Database.Vault;

/// <summary>Reads a tenant secret from the configured Vault KV v2 mount.</summary>
public interface IVaultSecretReader
{
    Task<T?> ReadTenantSecretAsync<T>(string secretPath, CancellationToken cancellationToken)
        where T : class;
}
