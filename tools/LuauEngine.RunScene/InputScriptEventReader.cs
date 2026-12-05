using System.Numerics;
using System.Text.Json;
using LuauEngine.Runtime;

namespace LuauEngine.RunScene;

// reads one input script event:
// { "frame", "key", "down" }, { "frame", "mouse", "down" }, { "frame", "move": [x, y] } or { "frame", "wheel" }
internal static class InputScriptEventReader
{
    private const string FrameProperty = "frame";
    private const string KeyProperty = "key";
    private const string MouseProperty = "mouse";
    private const string MoveProperty = "move";
    private const string WheelProperty = "wheel";
    private const string DownProperty = "down";
    private const int MoveComponentCount = 2;

    private static readonly string[] KnownProperties =
    {
        FrameProperty, KeyProperty, MouseProperty, MoveProperty, WheelProperty, DownProperty
    };

    private static readonly string[] KindProperties = { KeyProperty, MouseProperty, MoveProperty, WheelProperty };

    public static InputScriptEvent Read(JsonElement element, int index)
    {
        string location = "Input event " + index;
        if (element.ValueKind != JsonValueKind.Object)
        {
            throw new FormatException(location + " must be an object.");
        }

        HashSet<string> seen = ReadPropertyNames(element, location);
        if (!seen.Contains(FrameProperty))
        {
            throw new FormatException(location + " needs a frame field.");
        }

        string kind = ReadKind(seen, location);
        bool needsDown = kind is KeyProperty or MouseProperty;
        bool hasDown = seen.Contains(DownProperty);
        if (needsDown && !hasDown)
        {
            throw new FormatException(location + " " + kind + " events need exactly the fields frame, " + kind +
                " and down.");
        }

        if (!needsDown && hasDown)
        {
            throw new FormatException(location + " " + kind + " events must not have a down field.");
        }

        int frame = ReadFrame(element.GetProperty(FrameProperty), location);
        JsonElement value = element.GetProperty(kind);
        switch (kind)
        {
            case KeyProperty:
                Key key = ReadKey(value, location);
                return new KeyInputEvent(frame, key, ReadDown(element.GetProperty(DownProperty), location));
            case MouseProperty:
                MouseButton button = ReadMouseButton(value, location);
                return new MouseButtonInputEvent(frame, button, ReadDown(element.GetProperty(DownProperty), location));
            case MoveProperty:
                return new MouseMoveInputEvent(frame, ReadMove(value, location));
            default:
                return new WheelInputEvent(frame, ReadWheel(value, location));
        }
    }

    private static HashSet<string> ReadPropertyNames(JsonElement element, string location)
    {
        HashSet<string> seen = new(StringComparer.Ordinal);
        foreach (JsonProperty property in element.EnumerateObject())
        {
            bool isKnown = KnownProperties.Contains(property.Name, StringComparer.Ordinal);
            if (!isKnown)
            {
                throw new FormatException(location + " has unknown field '" + property.Name + "'.");
            }

            if (!seen.Add(property.Name))
            {
                throw new FormatException(location + " has field '" + property.Name + "' twice.");
            }
        }

        return seen;
    }

    private static string ReadKind(HashSet<string> seen, string location)
    {
        List<string> kinds = new();
        foreach (string kindProperty in KindProperties)
        {
            if (seen.Contains(kindProperty))
            {
                kinds.Add(kindProperty);
            }
        }

        if (kinds.Count != 1)
        {
            throw new FormatException(location + " needs exactly one of the fields key, mouse, move or wheel.");
        }

        return kinds[0];
    }

    private static int ReadFrame(JsonElement value, string location)
    {
        bool isWholeNumber = value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out _);
        if (!isWholeNumber || value.GetInt32() < 0)
        {
            throw new FormatException(location + " frame must be a whole number of 0 or more.");
        }

        return value.GetInt32();
    }

    // key names match the engine Key enum exactly, so "Space" works and "space" or "42" do not
    private static Key ReadKey(JsonElement value, string location)
    {
        if (value.ValueKind != JsonValueKind.String)
        {
            throw new FormatException(location + " key must be a string.");
        }

        string name = value.GetString() ?? string.Empty;
        bool isEnumName = Enum.GetNames<Key>().Contains(name, StringComparer.Ordinal);
        if (!isEnumName || name == nameof(Key.Unknown))
        {
            throw new FormatException(location + " has unknown key '" + name + "'.");
        }

        return Enum.Parse<Key>(name);
    }

    // mouse button names are lowercase like the script api: left, right or middle
    private static MouseButton ReadMouseButton(JsonElement value, string location)
    {
        if (value.ValueKind != JsonValueKind.String)
        {
            throw new FormatException(location + " mouse must be a string.");
        }

        string name = value.GetString() ?? string.Empty;
        switch (name)
        {
            case "left":
                return MouseButton.Left;
            case "right":
                return MouseButton.Right;
            case "middle":
                return MouseButton.Middle;
            default:
                throw new FormatException(location + " has unknown mouse button '" + name +
                    "'; use left, right or middle.");
        }
    }

    private static Vector2 ReadMove(JsonElement value, string location)
    {
        bool isArray = value.ValueKind == JsonValueKind.Array && value.GetArrayLength() == MoveComponentCount;
        if (!isArray)
        {
            throw new FormatException(location + " move must be an array of two numbers [x, y].");
        }

        float x = ReadFiniteFloat(value[0], location + " move x");
        float y = ReadFiniteFloat(value[1], location + " move y");
        return new Vector2(x, y);
    }

    private static double ReadWheel(JsonElement value, string location)
    {
        if (value.ValueKind != JsonValueKind.Number)
        {
            throw new FormatException(location + " wheel must be a number.");
        }

        return value.GetDouble();
    }

    private static float ReadFiniteFloat(JsonElement value, string description)
    {
        if (value.ValueKind != JsonValueKind.Number)
        {
            throw new FormatException(description + " must be a number.");
        }

        float number = (float)value.GetDouble();
        if (!float.IsFinite(number))
        {
            throw new FormatException(description + " is too large.");
        }

        return number;
    }

    private static bool ReadDown(JsonElement value, string location)
    {
        bool isBoolean = value.ValueKind is JsonValueKind.True or JsonValueKind.False;
        if (!isBoolean)
        {
            throw new FormatException(location + " down must be true or false.");
        }

        return value.GetBoolean();
    }
}
