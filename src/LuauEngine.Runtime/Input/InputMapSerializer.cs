using System.Globalization;
using System.Text;
using System.Text.Json;

namespace LuauEngine.Runtime;

// strict json for the one project input map asset; unknown fields fail so typos never become silent defaults
public static class InputMapSerializer
{
    public static InputMap Deserialize(string json, string sourceName = "input map")
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(json);
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(json);
        }
        catch (JsonException exception)
        {
            throw new InvalidOperationException(sourceName + " is invalid JSON: " + exception.Message, exception);
        }

        using (document)
        {
            JsonElement root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                throw Error(sourceName, "must contain a JSON object.");
            }

            RequireOnlyFields(root, sourceName, "formatVersion", "actions", "axes");
            int version = ReadRequiredInt(root, "formatVersion", sourceName);
            if (version != 1)
            {
                throw Error(sourceName, "has an unsupported format version.");
            }

            JsonElement actionsElement = RequiredProperty(root, "actions", sourceName);
            JsonElement axesElement = RequiredProperty(root, "axes", sourceName);
            InputAction[] actions = ReadActions(actionsElement, sourceName);
            InputAxis[] axes = ReadAxes(axesElement, sourceName);
            return new InputMap(actions, axes);
        }
    }

    public static string Serialize(InputMap map)
    {
        ArgumentNullException.ThrowIfNull(map);
        StringBuilder builder = new();
        builder.Append("{\n  \"formatVersion\": 1,\n  \"actions\": [\n");
        for (int index = 0; index < map.Actions.Count; index++)
        {
            InputAction action = map.Actions[index];
            builder.Append("    { \"name\": ").Append(Quote(action.Name))
                .Append(", \"bindings\": ").Append(BindingsJson(action.Bindings)).Append(" }");
            builder.Append(index + 1 == map.Actions.Count ? "\n" : ",\n");
        }

        builder.Append("  ],\n  \"axes\": [\n");
        for (int index = 0; index < map.Axes.Count; index++)
        {
            InputAxis axis = map.Axes[index];
            builder.Append("    {\n")
                .Append("      \"name\": ").Append(Quote(axis.Name)).Append(",\n")
                .Append("      \"negativeX\": ").Append(BindingsJson(axis.NegativeX)).Append(",\n")
                .Append("      \"positiveX\": ").Append(BindingsJson(axis.PositiveX)).Append(",\n")
                .Append("      \"negativeY\": ").Append(BindingsJson(axis.NegativeY)).Append(",\n")
                .Append("      \"positiveY\": ").Append(BindingsJson(axis.PositiveY)).Append('\n')
                .Append("    }");
            builder.Append(index + 1 == map.Axes.Count ? "\n" : ",\n");
        }

        builder.Append("  ]\n}\n");
        return builder.ToString();
    }

    public static string DefaultJson()
    {
        return Serialize(InputMap.Default);
    }

    private static InputAction[] ReadActions(JsonElement element, string sourceName)
    {
        if (element.ValueKind != JsonValueKind.Array)
        {
            throw Error(sourceName, "actions must be an array.");
        }

        List<InputAction> actions = new();
        foreach (JsonElement actionElement in element.EnumerateArray())
        {
            if (actionElement.ValueKind != JsonValueKind.Object)
            {
                throw Error(sourceName, "each action must be an object.");
            }

            RequireOnlyFields(actionElement, sourceName, "name", "bindings");
            string name = ReadRequiredName(actionElement, "name", sourceName);
            JsonElement bindingsElement = RequiredProperty(actionElement, "bindings", sourceName);
            InputBinding[] bindings = ReadBindings(bindingsElement, sourceName, "action '" + name + "'");
            actions.Add(new InputAction(name, bindings));
        }

        return actions.ToArray();
    }

    private static InputAxis[] ReadAxes(JsonElement element, string sourceName)
    {
        if (element.ValueKind != JsonValueKind.Array)
        {
            throw Error(sourceName, "axes must be an array.");
        }

        List<InputAxis> axes = new();
        foreach (JsonElement axisElement in element.EnumerateArray())
        {
            if (axisElement.ValueKind != JsonValueKind.Object)
            {
                throw Error(sourceName, "each axis must be an object.");
            }

            RequireOnlyFields(axisElement, sourceName, "name", "negativeX", "positiveX", "negativeY", "positiveY");
            string name = ReadRequiredName(axisElement, "name", sourceName);
            string owner = "axis '" + name + "'";
            InputAxis axis = new(
                name,
                ReadBindings(RequiredProperty(axisElement, "negativeX", sourceName), sourceName, owner + " negativeX"),
                ReadBindings(RequiredProperty(axisElement, "positiveX", sourceName), sourceName, owner + " positiveX"),
                ReadBindings(RequiredProperty(axisElement, "negativeY", sourceName), sourceName, owner + " negativeY"),
                ReadBindings(RequiredProperty(axisElement, "positiveY", sourceName), sourceName, owner + " positiveY"));
            axes.Add(axis);
        }

        return axes.ToArray();
    }

    private static InputBinding[] ReadBindings(JsonElement element, string sourceName, string owner)
    {
        if (element.ValueKind != JsonValueKind.Array)
        {
            throw Error(sourceName, owner + " bindings must be an array.");
        }

        List<InputBinding> bindings = new();
        foreach (JsonElement bindingElement in element.EnumerateArray())
        {
            if (bindingElement.ValueKind != JsonValueKind.String)
            {
                throw Error(sourceName, owner + " bindings must be strings.");
            }

            bindings.Add(ParseBinding(bindingElement.GetString() ?? string.Empty, sourceName, owner));
        }

        return bindings.ToArray();
    }

    public static InputBinding ParseBinding(string value, string sourceName = "input map", string owner = "binding")
    {
        if (Enum.TryParse(value, ignoreCase: true, out Key key) && Enum.IsDefined(key) && key != Key.Unknown)
        {
            return InputBinding.FromKey(key);
        }

        const string mousePrefix = "Mouse";
        if (value.StartsWith(mousePrefix, StringComparison.OrdinalIgnoreCase) &&
            Enum.TryParse(value[mousePrefix.Length..], ignoreCase: true, out MouseButton button) &&
            Enum.IsDefined(button))
        {
            return InputBinding.FromMouseButton(button);
        }

        throw Error(sourceName, owner + " has unknown binding '" + value + "'.");
    }

    private static string BindingsJson(IReadOnlyList<InputBinding> bindings)
    {
        string[] names = new string[bindings.Count];
        for (int index = 0; index < bindings.Count; index++)
        {
            names[index] = Quote(bindings[index].ToString());
        }

        return "[" + string.Join(", ", names) + "]";
    }


    private static string Quote(string value)
    {
        return "\"" + JsonEncodedText.Encode(value).ToString() + "\"";
    }

    private static JsonElement RequiredProperty(JsonElement element, string name, string sourceName)
    {
        if (!element.TryGetProperty(name, out JsonElement value))
        {
            throw Error(sourceName, "is missing '" + name + "'.");
        }

        return value;
    }

    private static string ReadRequiredName(JsonElement element, string name, string sourceName)
    {
        JsonElement value = RequiredProperty(element, name, sourceName);
        if (value.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(value.GetString()))
        {
            throw Error(sourceName, "'" + name + "' must be a non-empty string.");
        }

        return value.GetString()!;
    }

    private static int ReadRequiredInt(JsonElement element, string name, string sourceName)
    {
        JsonElement value = RequiredProperty(element, name, sourceName);
        if (value.ValueKind != JsonValueKind.Number || !value.TryGetInt32(out int number))
        {
            throw Error(sourceName, "'" + name + "' must be an integer.");
        }

        return number;
    }

    private static void RequireOnlyFields(JsonElement element, string sourceName, params string[] allowed)
    {
        HashSet<string> allowedNames = allowed.ToHashSet(StringComparer.Ordinal);
        foreach (JsonProperty property in element.EnumerateObject())
        {
            if (!allowedNames.Contains(property.Name))
            {
                throw Error(sourceName, "has unknown field '" + property.Name + "'.");
            }
        }
    }

    private static InvalidOperationException Error(string sourceName, string message)
    {
        return new InvalidOperationException("Input map '" + sourceName + "' " + message);
    }
}
