using System.Text.Json;
using LuauEngine.Runtime;

namespace LuauEngine.RunScene;

// strict JSON: an array of { "frame": 0, "key": "Space", "down": true } objects, nothing else allowed
public sealed class InputScript
{
    private const string FrameProperty = "frame";
    private const string KeyProperty = "key";
    private const string DownProperty = "down";
    private const int PropertyCount = 3;

    private InputScript(IReadOnlyList<InputScriptEvent> events)
    {
        Events = events;
    }

    public static InputScript Empty { get; } = new(Array.Empty<InputScriptEvent>());

    public IReadOnlyList<InputScriptEvent> Events { get; }

    public static InputScript Load(string path)
    {
        string fullPath = Path.GetFullPath(path);
        if (!File.Exists(fullPath))
        {
            throw new FileNotFoundException("Input script '" + fullPath + "' does not exist.", fullPath);
        }

        return Parse(File.ReadAllText(fullPath));
    }

    public static InputScript Parse(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        using JsonDocument document = ParseDocument(json);
        JsonElement root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Array)
        {
            throw new FormatException("Input script must be a JSON array of events.");
        }

        List<InputScriptEvent> events = new();
        int index = 0;
        foreach (JsonElement element in root.EnumerateArray())
        {
            events.Add(ParseEvent(element, index));
            index++;
        }

        return new InputScript(events);
    }

    public void RequireWithin(int frames)
    {
        foreach (InputScriptEvent inputEvent in Events)
        {
            if (inputEvent.Frame >= frames)
            {
                throw new ArgumentException(
                    "Input event for " + inputEvent.Key + " is at frame " + inputEvent.Frame +
                    ", but the run only has frames 0 to " + (frames - 1) + ".");
            }
        }
    }

    public void ApplyFrame(int frame, InputState input)
    {
        ArgumentNullException.ThrowIfNull(input);
        foreach (InputScriptEvent inputEvent in Events)
        {
            if (inputEvent.Frame != frame)
            {
                continue;
            }

            if (inputEvent.Down)
            {
                input.KeyDown(inputEvent.Key);
            }
            else
            {
                input.KeyUp(inputEvent.Key);
            }
        }
    }

    private static JsonDocument ParseDocument(string json)
    {
        try
        {
            return JsonDocument.Parse(json);
        }
        catch (JsonException exception)
        {
            throw new FormatException("Input script is not valid JSON: " + exception.Message, exception);
        }
    }

    private static InputScriptEvent ParseEvent(JsonElement element, int index)
    {
        string location = "Input event " + index;
        if (element.ValueKind != JsonValueKind.Object)
        {
            throw new FormatException(location + " must be an object.");
        }

        HashSet<string> seen = new(StringComparer.Ordinal);
        foreach (JsonProperty property in element.EnumerateObject())
        {
            bool isKnown = property.Name is FrameProperty or KeyProperty or DownProperty;
            if (!isKnown)
            {
                throw new FormatException(location + " has unknown field '" + property.Name + "'.");
            }

            if (!seen.Add(property.Name))
            {
                throw new FormatException(location + " has field '" + property.Name + "' twice.");
            }
        }

        if (seen.Count != PropertyCount)
        {
            throw new FormatException(location + " needs exactly the fields frame, key and down.");
        }

        int frame = ReadFrame(element.GetProperty(FrameProperty), location);
        Key key = ReadKey(element.GetProperty(KeyProperty), location);
        bool down = ReadDown(element.GetProperty(DownProperty), location);
        return new InputScriptEvent(frame, key, down);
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
