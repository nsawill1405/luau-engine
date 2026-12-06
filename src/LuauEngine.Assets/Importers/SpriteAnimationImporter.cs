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

            RequireObjectFields(root, RequiredFields, path, "sprite animation");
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
            return new SpriteAnimationData(texture, frameWidth, frameHeight, spacing, margin, clips);
        }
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

            RequireObjectFields(clipElement, RequiredClipFields, path, "clip");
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
        string path,
        string owner)
    {
        foreach (JsonProperty property in objectElement.EnumerateObject())
        {
            if (!requiredFields.Contains(property.Name))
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
