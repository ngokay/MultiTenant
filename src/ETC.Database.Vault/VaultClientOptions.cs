namespace ETC.Database.Vault;

/// <summary>Vault bootstrap, tenant path and application configuration settings.</summary>
public sealed class VaultClientOptions
{
    public string Address { get; set; } = string.Empty;
    public string Token { get; set; } = string.Empty;
    public string KvMount { get; set; } = "secret";
    public string PathPrefix { get; set; } = string.Empty;
    public bool LoadApplicationConfig { get; set; }
    public string ConfigurationPath { get; set; } = "DatabaseCore";
    public int ConfigurationRefreshIntervalSeconds { get; set; } = 30;

    public bool IsValid()
    {
        if (!Uri.TryCreate(Address, UriKind.Absolute, out var address) ||
            (address.Scheme != Uri.UriSchemeHttps && !(address.IsLoopback && address.Scheme == Uri.UriSchemeHttp)) ||
            string.IsNullOrWhiteSpace(Token))
            return false;

        return IsSafePath(KvMount) &&
               IsSafeOptionalPath(PathPrefix) &&
               IsSafePath(ConfigurationPath) &&
               (!LoadApplicationConfig || ConfigurationRefreshIntervalSeconds > 0);
    }

    private static bool IsSafeOptionalPath(string path) =>
        string.IsNullOrWhiteSpace(path) || IsSafePath(path);

    private static bool IsSafePath(string path) =>
        !string.IsNullOrWhiteSpace(path) &&
        path.Split('/', StringSplitOptions.RemoveEmptyEntries)
            .All(segment => segment is not ("." or ".."));
}
