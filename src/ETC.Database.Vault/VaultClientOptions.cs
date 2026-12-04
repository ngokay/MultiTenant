namespace ETC.Database.Vault;

/// <summary>Connection and token authentication settings for HashiCorp Vault.</summary>
public sealed class VaultClientOptions
{
    public string Address { get; set; } = string.Empty;
    public string Token { get; set; } = string.Empty;
    public string KvMount { get; set; } = "secret";

    public bool IsValid()
    {
        if (!Uri.TryCreate(Address, UriKind.Absolute, out var address) ||
            (address.Scheme != Uri.UriSchemeHttps && !(address.IsLoopback && address.Scheme == Uri.UriSchemeHttp)) ||
            string.IsNullOrWhiteSpace(Token))
            return false;

        return IsSafePath(KvMount);
    }

    private static bool IsSafePath(string path) =>
        !string.IsNullOrWhiteSpace(path) &&
        path.Split('/', StringSplitOptions.RemoveEmptyEntries)
            .All(segment => segment is not ("." or ".."));
}
