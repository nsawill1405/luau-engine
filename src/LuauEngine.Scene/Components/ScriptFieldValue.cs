using System.Text.Json;
using System.Text.Json.Serialization;

namespace LuauEngine.Scene;

public enum ScriptFieldKind
{
    Number,
    Boolean,
    String,
    Vector3
}

public sealed class ScriptFieldValue
{
    private ScriptFieldValue(ScriptFieldKind kind, double number, bool boolean, string text, Vector3 vector)
    {
        Kind = kind;
        NumberValue = number;
        BooleanValue = boolean;
        StringValue = text;
        VectorValue = vector;
    }

    public ScriptFieldKind Kind { get; }

    public double NumberValue { get; }

    public bool BooleanValue { get; }

    public string StringValue { get; }

    public Vector3 VectorValue { get; }

    public static ScriptFieldValue FromNumber(double value)
    {
        return new ScriptFieldValue(ScriptFieldKind.Number, value, false, string.Empty, Vector3.Zero);
    }

    public static ScriptFieldValue FromBoolean(bool value)
    {
        return new ScriptFieldValue(ScriptFieldKind.Boolean, 0.0, value, string.Empty, Vector3.Zero);
    }

    public static ScriptFieldValue FromString(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return new ScriptFieldValue(ScriptFieldKind.String, 0.0, false, value, Vector3.Zero);
    }

    public static ScriptFieldValue FromVector3(Vector3 value)
    {
        return new ScriptFieldValue(ScriptFieldKind.Vector3, 0.0, false, string.Empty, value);
    }

    public ScriptFieldValue Clone()
    {
        return new ScriptFieldValue(Kind, NumberValue, BooleanValue, StringValue, VectorValue);
    }
}

// strict shape: { "type": "number"|"boolean"|"string"|"vector3", "value": number|bool|string|[x,y,z] }
public sealed class ScriptFieldValueJsonConverter : JsonConverter<ScriptFieldValue>
{
    public override ScriptFieldValue Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        using JsonDocument document = JsonDocument.ParseValue(ref reader);
        JsonElement root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
        {
            throw new JsonException("Script field values must be objects.");
        }

        string? type = null;
        JsonElement value = default;
        bool hasValue = false;
        foreach (JsonProperty property in root.EnumerateObject())
        {
            if (property.NameEquals("type"))
            {
                type = property.Value.GetString();
            }
            else if (property.NameEquals("value"))
            {
                value = property.Value.Clone();
                hasValue = true;
            }
            else
            {
                throw new JsonException($"Unknown script field entry '{property.Name}'.");
            }
        }

        if (type is null || !hasValue)
        {
            throw new JsonException("Script field values require 'type' and 'value'.");
        }

        return type switch
        {
            "number" => ReadNumber(value),
            "boolean" => ReadBoolean(value),
            "string" => ReadString(value),
            "vector3" => ReadVector(value),
            _ => throw new JsonException($"Unknown script field type '{type}'.")
        };
    }

    public override void Write(Utf8JsonWriter writer, ScriptFieldValue fieldValue, JsonSerializerOptions options)
    {
        writer.WriteStartObject();
        switch (fieldValue.Kind)
        {
            case ScriptFieldKind.Number:
                writer.WriteString("type", "number");
                writer.WriteNumber("value", fieldValue.NumberValue);
                break;
            case ScriptFieldKind.Boolean:
                writer.WriteString("type", "boolean");
                writer.WriteBoolean("value", fieldValue.BooleanValue);
                break;
            case ScriptFieldKind.String:
                writer.WriteString("type", "string");
                writer.WriteString("value", fieldValue.StringValue);
                break;
            case ScriptFieldKind.Vector3:
                writer.WriteString("type", "vector3");
                writer.WritePropertyName("value");
                writer.WriteStartArray();
                writer.WriteNumberValue(fieldValue.VectorValue.X);
                writer.WriteNumberValue(fieldValue.VectorValue.Y);
                writer.WriteNumberValue(fieldValue.VectorValue.Z);
                writer.WriteEndArray();
                break;
            default:
                throw new JsonException($"Unknown script field kind '{fieldValue.Kind}'.");
        }

        writer.WriteEndObject();
    }

    private static ScriptFieldValue ReadNumber(JsonElement value)
    {
        if (value.ValueKind != JsonValueKind.Number)
        {
            throw new JsonException("A number script field requires a JSON number value.");
        }

        return ScriptFieldValue.FromNumber(value.GetDouble());
    }

    private static ScriptFieldValue ReadBoolean(JsonElement value)
    {
        if (value.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
        {
            throw new JsonException("A boolean script field requires a JSON boolean value.");
        }

        return ScriptFieldValue.FromBoolean(value.GetBoolean());
    }

    private static ScriptFieldValue ReadString(JsonElement value)
    {
        if (value.ValueKind != JsonValueKind.String)
        {
            throw new JsonException("A string script field requires a JSON string value.");
        }

        return ScriptFieldValue.FromString(value.GetString() ?? string.Empty);
    }

    private static ScriptFieldValue ReadVector(JsonElement value)
    {
        if (value.ValueKind != JsonValueKind.Array || value.GetArrayLength() != 3)
        {
            throw new JsonException("A vector3 script field requires a [x, y, z] array value.");
        }

        var components = new double[3];
        int index = 0;
        foreach (JsonElement element in value.EnumerateArray())
        {
            if (element.ValueKind != JsonValueKind.Number)
            {
                throw new JsonException("A vector3 script field requires numeric components.");
            }

            components[index] = element.GetDouble();
            index++;
        }

        return ScriptFieldValue.FromVector3(new Vector3(components[0], components[1], components[2]));
    }
}
