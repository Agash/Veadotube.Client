using System.Text.Json;
using System.Text.Json.Serialization;

namespace Veadotube.Client.Internal;

/// <summary>
/// Reads and writes a number: on its own, or in an object with its range. An empty object is a node without a number.
/// </summary>
internal sealed class NumberConverter : JsonConverter<VeadotubeNumber?>
{
    public override VeadotubeNumber? Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options
    )
    {
        if (reader.TokenType is JsonTokenType.Number)
        {
            return new(reader.GetDouble());
        }

        if (reader.TokenType is not JsonTokenType.StartObject)
        {
            reader.Skip();
            return null;
        }

        double? value = null;
        double? min = null;
        double? max = null;
        while (reader.Read() && reader.TokenType is JsonTokenType.PropertyName)
        {
            string? name = reader.GetString();
            _ = reader.Read();
            if (reader.TokenType is not JsonTokenType.Number)
            {
                reader.Skip();
                continue;
            }

            switch (name)
            {
                case "value":
                    value = reader.GetDouble();
                    break;
                case "min":
                    min = reader.GetDouble();
                    break;
                case "max":
                    max = reader.GetDouble();
                    break;
            }
        }

        return value is { } number
            ? new(number, min is { } low && max is { } high ? new NumberRange(low, high) : null)
            : null;
    }

    public override void Write(
        Utf8JsonWriter writer,
        VeadotubeNumber? value,
        JsonSerializerOptions options
    )
    {
        switch (value)
        {
            case { Range: { } range } number:
                writer.WriteStartObject();
                writer.WriteNumber("value"u8, number.Value);
                writer.WriteNumber("min"u8, range.Min);
                writer.WriteNumber("max"u8, range.Max);
                writer.WriteEndObject();
                break;
            case { } number:
                writer.WriteNumberValue(number.Value);
                break;
            default:
                writer.WriteNullValue();
                break;
        }
    }
}
