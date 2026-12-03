namespace ETC.Database.Domain.Common;

/// <summary>Normalizes tenant identifiers consistently across all application layers.</summary>
public static class TenantCodeNormalizer
{
    public static string Normalize(string tenantCode)
    {
        if (string.IsNullOrWhiteSpace(tenantCode))
            throw new ArgumentException("TenantCode is required.", nameof(tenantCode));

        return tenantCode.Trim().ToUpperInvariant();
    }

    public static bool TryNormalize(string? tenantCode, out string normalized)
    {
        if (string.IsNullOrWhiteSpace(tenantCode))
        {
            normalized = string.Empty;
            return false;
        }

        normalized = tenantCode.Trim().ToUpperInvariant();
        return true;
    }
}
