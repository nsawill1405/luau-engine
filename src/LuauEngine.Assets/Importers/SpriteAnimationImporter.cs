using System.Text.Json;

namespace LuauEngine.Assets.Importers;

internal static class SpriteAnimationImporter
{
    private static readonly string[] RequiredFields =
    {
        "formatVersion",
        "texture",
        "frameWidth",
        "frameHeight",
        "spacing",
        "margin",
        "clips"
    };

    private static readonly string[] OptionalFields =
    {
        "states",
        "transitions"
    };

    private static readonly string[] RequiredClipFields =
    {
        "name",
        "frames",
        "framesPerSecond",
        "loop"
    };

    internal static SpriteAnimationData Import(string path)
    {
        return Parse(File.ReadAllText(path), path);
    }

    internal static SpriteAnimationData Parse(string json, string path)
    {
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(json);
        }
        catch (JsonException exception)
        {
            throw new AssetImportException(
                "Sprite animation '" + path + "' is invalid JSON: " + exception.Message,
                exception);
        }

        using (document)
        {
            JsonElement root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                throw Error(path, "must contain a JSON object.");
            }

            RequireObjectFields(root, RequiredFields, OptionalFields, path, "sprite animation");
            int version = ReadInt(root, "formatVersion", path);
            if (version != 1)
            {
                throw Error(path, "has an unsupported format version.");
            }

            AssetId? texture = ReadTexture(root.GetProperty("texture"), path);
            int frameWidth = ReadInt(root, "frameWidth", path);
            int frameHeight = ReadInt(root, "frameHeight", path);
            int spacing = ReadInt(root, "spacing", path);
            int margin = ReadInt(root, "margin", path);
            if (frameWidth <= 0 || frameHeight <= 0)
            {
                throw Error(path, "frameWidth and frameHeight must be positive.");
            }

            if (spacing < 0 || margin < 0)
            {
                throw Error(path, "spacing and margin cannot be negative.");
            }

            IReadOnlyList<SpriteAnimationClipData> clips = ReadClips(root.GetProperty("clips"), path);
            IReadOnlyList<SpriteAnimationStateData> states = ReadStates(root, clips, path);
            IReadOnlyList<SpriteAnimationTransitionData> transitions = ReadTransitions(root, states, path);
            return new SpriteAnimationData(
                texture,
                frameWidth,
                frameHeight,
                spacing,
                margin,
                clips,
                states,
                transitions);
        }
    }

    private static IReadOnlyList<SpriteAnimationStateData> ReadStates(
        JsonElement root,
        IReadOnlyList<SpriteAnimationClipData> clips,
        string path)
    {
        if (!root.TryGetProperty("states", out JsonElement element))
        {
            return Array.Empty<SpriteAnimationStateData>();
        }

        if (element.ValueKind != JsonValueKind.Array)
        {
            throw Error(path, "states must be an array.");
        }

        List<SpriteAnimationStateData> states = new();
        HashSet<string> names = new(StringComparer.Ordinal);
        foreach (JsonElement stateElement in element.EnumerateArray())
        {
            if (stateElement.ValueKind != JsonValueKind.Object)
            {
                throw Error(path, "each state must be an object.");
            }

            RequireObjectFields(stateElement, new[] { "name", "clip", "speed" }, [], path, "state");
            string name = stateElement.GetProperty("name").GetString() ?? string.Empty;
            string clip = stateElement.GetProperty("clip").GetString() ?? string.Empty;
            double speed = ReadDouble(stateElement, "speed", path);
            if (string.IsNullOrWhiteSpace(name) || !names.Add(name))
            {
                throw Error(path, "state names must be non-empty and unique.");
            }

            if (!clips.Any(candidate => candidate.Name == clip))
            {
                throw Error(path, "state '" + name + "' uses missing clip '" + clip + "'.");
            }

            if (!double.IsFinite(speed) || speed <= 0.0)
            {
                throw Error(path, "state '" + name + "' speed must be finite and positive.");
            }

            states.Add(new SpriteAnimationStateData(name, clip, speed));
        }

        return states;
    }

    private static IReadOnlyList<SpriteAnimationTransitionData> ReadTransitions(
        JsonElement root,
        IReadOnlyList<SpriteAnimationStateData> states,
        string path)
    {
        if (!root.TryGetProperty("transitions", out JsonElement element))
        {
            return Array.Empty<SpriteAnimationTransitionData>();
        }

        if (element.ValueKind != JsonValueKind.Array)
        {
            throw Error(path, "transitions must be an array.");
        }

        List<SpriteAnimationTransitionData> transitions = new();
        foreach (JsonElement transitionElement in element.EnumerateArray())
        {
            if (transitionElement.ValueKind != JsonValueKind.Object)
            {
                throw Error(path, "each transition must be an object.");
            }

            string[] fields = { "from", "to", "parameter", "condition", "value" };
            RequireObjectFields(transitionElement, fields, [], path, "transition");
            string from = transitionElement.GetProperty("from").GetString() ?? string.Empty;
            string to = transitionElement.GetProperty("to").GetString() ?? string.Empty;
            string parameter = transitionElement.GetProperty("parameter").GetString() ?? string.Empty;
            string conditionText = transitionElement.GetProperty("condition").GetString() ?? string.Empty;
            double value = ReadDouble(transitionElement, "value", path);
            if (string.IsNullOrWhiteSpace(parameter))
            {
                throw Error(path, "transition parameters cannot be empty.");
            }

            if (from != "*" && !states.Any(state => state.Name == from))
            {
                throw Error(path, "transition uses missing state '" + from + "'.");
            }

            if (!states.Any(state => state.Name == to))
            {
                throw Error(path, "transition uses missing state '" + to + "'.");
            }

            SpriteAnimationTransitionCondition condition = conditionText switch
            {
                "greater" => SpriteAnimationTransitionCondition.Greater,
                "less" => SpriteAnimationTransitionCondition.Less,
                "equal" => SpriteAnimationTransitionCondition.Equal,
                "notEqual" => SpriteAnimationTransitionCondition.NotEqual,
                _ => throw Error(path, "transition condition must be greater, less, equal, or notEqual.")
            };
            if (!double.IsFinite(value))
            {
                throw Error(path, "transition values must be finite.");
            }

            transitions.Add(new SpriteAnimationTransitionData(from, to, parameter, condition, value));
        }

        if (transitions.Count > 0 && states.Count == 0)
        {
            throw Error(path, "transitions need at least one state.");
        }

        return transitions;
    }

    private static IReadOnlyList<SpriteAnimationClipData> ReadClips(JsonElement element, string path)
    {
        if (element.ValueKind != JsonValueKind.Array)
        {
            throw Error(path, "clips must be an array.");
        }

        List<SpriteAnimationClipData> clips = new();
        HashSet<string> names = new(StringComparer.Ordinal);
        foreach (JsonElement clipElement in element.EnumerateArray())
        {
            if (clipElement.ValueKind != JsonValueKind.Object)
            {
                throw Error(path, "each clip must be an object.");
            }

            RequireObjectFields(clipElement, RequiredClipFields, [], path, "clip");
            string name = clipElement.GetProperty("name").GetString() ?? string.Empty;
            if (string.IsNullOrWhiteSpace(name))
            {
                throw Error(path, "clip names cannot be empty.");
            }

            if (!names.Add(name))
            {
                throw Error(path, "clip name '" + name + "' is used twice.");
            }

            IReadOnlyList<int> frames = ReadFrames(clipElement.GetProperty("frames"), path, name);
            double framesPerSecond = ReadDouble(clipElement, "framesPerSecond", path);
            if (!double.IsFinite(framesPerSecond) || framesPerSecond <= 0.0)
            {
                throw Error(path, "clip '" + name + "' framesPerSecond must be finite and positive.");
            }

            if (clipElement.GetProperty("loop").ValueKind is not JsonValueKind.True and not JsonValueKind.False)
            {
                throw Error(path, "clip '" + name + "' loop must be a boolean.");
            }

            bool loop = clipElement.GetProperty("loop").GetBoolean();
            clips.Add(new SpriteAnimationClipData(name, frames, framesPerSecond, loop));
        }

        if (clips.Count == 0)
        {
            throw Error(path, "needs at least one clip.");
        }

        return clips;
    }

    private static IReadOnlyList<int> ReadFrames(JsonElement element, string path, string clipName)
    {
        if (element.ValueKind != JsonValueKind.Array)
        {
            throw Error(path, "clip '" + clipName + "' frames must be an array.");
        }

        List<int> frames = new();
        foreach (JsonElement frameElement in element.EnumerateArray())
        {
            if (frameElement.ValueKind != JsonValueKind.Number || !frameElement.TryGetInt32(out int frame))
            {
                throw Error(path, "clip '" + clipName + "' frames must contain only integers.");
            }

            if (frame < 0)
            {
                throw Error(path, "clip '" + clipName + "' has a negative frame index.");
            }

            frames.Add(frame);
        }

        if (frames.Count == 0)
        {
            throw Error(path, "clip '" + clipName + "' needs at least one frame.");
        }

        return frames;
    }

    private static void RequireObjectFields(
        JsonElement objectElement,
        string[] requiredFields,
        string[] optionalFields,
        string path,
        string owner)
    {
        foreach (JsonProperty property in objectElement.EnumerateObject())
        {
            if (!requiredFields.Contains(property.Name) && !optionalFields.Contains(property.Name))
            {
                throw Error(path, "has unknown field '" + property.Name + "'.");
            }
        }

        foreach (string field in requiredFields)
        {
            if (!objectElement.TryGetProperty(field, out _))
            {
                throw Error(path, owner + " is missing '" + field + "'.");
            }
        }
    }

    private static AssetId? ReadTexture(JsonElement element, string path)
    {
        if (element.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        string? text = element.ValueKind == JsonValueKind.String ? element.GetString() : null;
        if (string.IsNullOrWhiteSpace(text) ||
            !Guid.TryParseExact(text, "D", out Guid guid) ||
            guid == Guid.Empty)
        {
            throw Error(path, "texture must be null or a non-empty GUID in D format.");
        }

        return new AssetId(guid);
    }

    private static int ReadInt(JsonElement root, string propertyName, string path)
    {
        JsonElement element = root.GetProperty(propertyName);
        if (element.ValueKind != JsonValueKind.Number || !element.TryGetInt32(out int value))
        {
            throw Error(path, propertyName + " must be an integer.");
        }

        return value;
    }

    private static double ReadDouble(JsonElement root, string propertyName, string path)
    {
        JsonElement element = root.GetProperty(propertyName);
        if (element.ValueKind != JsonValueKind.Number || !element.TryGetDouble(out double value))
        {
            throw Error(path, propertyName + " must be a number.");
        }

        return value;
    }

    private static AssetImportException Error(string path, string message)
    {
        return new AssetImportException("Sprite animation '" + path + "' " + message);
    }
}
