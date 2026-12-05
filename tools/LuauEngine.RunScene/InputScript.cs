using System.Text.Json;
using LuauEngine.Runtime;

namespace LuauEngine.RunScene;

// strict JSON: an array of event objects, nothing else allowed. each event has a frame and exactly one of
// key (with down), mouse (with down), move or wheel; InputScriptEventReader checks the shape
public sealed class InputScript
{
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
            events.Add(InputScriptEventReader.Read(element, index));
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
                    "Input event for " + inputEvent.Description + " is at frame " + inputEvent.Frame +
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

            inputEvent.Apply(input);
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
}
