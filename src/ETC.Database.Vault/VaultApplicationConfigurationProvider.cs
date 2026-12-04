using System.Text.Json;
using Microsoft.Extensions.Configuration;

namespace ETC.Database.Vault;

public sealed class VaultApplicationConfigurationProvider<TConfiguration> : ConfigurationProvider, IConfigurationSource
    where TConfiguration : class
{
    public IConfigurationProvider Build(IConfigurationBuilder builder) => this;

    public override void Load() { }

    public void Replace(TConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        var values = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        using var document = JsonDocument.Parse(JsonSerializer.Serialize(configuration));
        Flatten(document.RootElement, "DatabaseCore", values);

        if (Data.Count == values.Count && Data.All(pair => values.TryGetValue(pair.Key, out var value) && value == pair.Value))
            return;

        Data = values;
        OnReload();
    }

    private static void Flatten(JsonElement element, string prefix, IDictionary<string, string?> values)
    {
        foreach (var property in element.EnumerateObject())
        {
            // Keep Vault address, mount and bootstrap credentials in deployment configuration.
            if (prefix == "DatabaseCore" && property.Name.Equals("Vault", StringComparison.OrdinalIgnoreCase))
                continue;

            var key = $"{prefix}:{property.Name}";
            switch (property.Value.ValueKind)
            {
                case JsonValueKind.Object:
                    Flatten(property.Value, key, values);
                    break;
                case JsonValueKind.Array:
                    for (var index = 0; index < property.Value.GetArrayLength(); index++)
                        FlattenArrayValue(property.Value[index], $"{key}:{index}", values);
                    break;
                case JsonValueKind.String:
                    values[key] = property.Value.GetString();
                    break;
                case JsonValueKind.Number:
                    values[key] = property.Value.GetRawText();
                    break;
                case JsonValueKind.True:
                    values[key] = bool.TrueString;
                    break;
                case JsonValueKind.False:
                    values[key] = bool.FalseString;
                    break;
                case JsonValueKind.Null:
                    values[key] = null;
                    break;
            }
        }
    }

    private static void FlattenArrayValue(JsonElement element, string key, IDictionary<string, string?> values)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            Flatten(element, key, values);
            return;
        }

        values[key] = element.ValueKind switch
        {
            JsonValueKind.String => element.GetString(),
            JsonValueKind.Number => element.GetRawText(),
            JsonValueKind.True => bool.TrueString,
            JsonValueKind.False => bool.FalseString,
            JsonValueKind.Null => null,
            _ => element.GetRawText()
        };
    }
}
