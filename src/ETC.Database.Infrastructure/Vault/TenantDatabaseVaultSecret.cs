using System.Text.Json.Serialization;

namespace ETC.Database.Infrastructure.Vault;

/// <summary>Secret payload shape used by the tenant database Vault provider.</summary>
public class TenantDatabaseVaultSecret
{
    [JsonPropertyName("tenantCode")]
    public string? TenantCode { get; set; }
    [JsonPropertyName("connectionString")]
    public string? ConnectionString { get; set; }
    [JsonPropertyName("version")]
    public long Version { get; set; }
    [JsonPropertyName("isActive")]
    public bool IsActive { get; set; } = true;
    [JsonPropertyName("updatedAt")]
    public DateTimeOffset? UpdatedAt { get; set; }
}
