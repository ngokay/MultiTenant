using System.Text.Json;
using System.Text.Json.Serialization;

namespace ETC.Database.Api.Serialization;

/// <summary>Lets FluentValidation report invalid UUID input for the decorated request property.</summary>
public sealed class InvalidGuidAsEmptyConverter : JsonConverter<Guid>
{
    public override bool HandleNull => true;

    public override Guid Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.String &&
            Guid.TryParse(reader.GetString(), out var value))
        {
            return value;
        }

        if (reader.TokenType is JsonTokenType.StartObject or JsonTokenType.StartArray)
            reader.Skip();

        return Guid.Empty;
    }

    public override void Write(Utf8JsonWriter writer, Guid value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value);
}
