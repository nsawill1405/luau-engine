using System.Text.Json;
using LuauEngine.Assets.Importers;

namespace LuauEngine.Assets;

public static class SpriteAnimationSerializer
{
    public static SpriteAnimationData Deserialize(string json, string sourceName = "sprite animation")
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(json);
        return SpriteAnimationImporter.Parse(json, sourceName);
    }

    public static string Serialize(SpriteAnimationData data)
    {
        ArgumentNullException.ThrowIfNull(data);
        Validate(data);

        using MemoryStream stream = new();
        using (Utf8JsonWriter writer = new(stream, new JsonWriterOptions { Indented = true }))
        {
            writer.WriteStartObject();
            writer.WriteNumber("formatVersion", 1);
            if (data.Texture is AssetId texture)
            {
                writer.WriteString("texture", texture.ToString());
            }
            else
            {
                writer.WriteNull("texture");
            }

            writer.WriteNumber("frameWidth", data.FrameWidth);
            writer.WriteNumber("frameHeight", data.FrameHeight);
            writer.WriteNumber("spacing", data.Spacing);
            writer.WriteNumber("margin", data.Margin);
            writer.WritePropertyName("clips");
            writer.WriteStartArray();
            foreach (SpriteAnimationClipData clip in data.Clips)
            {
                writer.WriteStartObject();
                writer.WriteString("name", clip.Name);
                writer.WritePropertyName("frames");
                writer.WriteStartArray();
                foreach (int frame in clip.Frames)
                {
                    writer.WriteNumberValue(frame);
                }

                writer.WriteEndArray();
                writer.WriteNumber("framesPerSecond", clip.FramesPerSecond);
                writer.WriteBoolean("loop", clip.Loop);
                writer.WriteEndObject();
            }

            writer.WriteEndArray();
            if (data.States.Count > 0)
            {
                writer.WritePropertyName("states");
                writer.WriteStartArray();
                foreach (SpriteAnimationStateData state in data.States)
                {
                    writer.WriteStartObject();
                    writer.WriteString("name", state.Name);
                    writer.WriteString("clip", state.Clip);
                    writer.WriteNumber("speed", state.Speed);
                    writer.WriteEndObject();
                }

                writer.WriteEndArray();
            }

            if (data.Transitions.Count > 0)
            {
                writer.WritePropertyName("transitions");
                writer.WriteStartArray();
                foreach (SpriteAnimationTransitionData transition in data.Transitions)
                {
                    writer.WriteStartObject();
                    writer.WriteString("from", transition.From);
                    writer.WriteString("to", transition.To);
                    writer.WriteString("parameter", transition.Parameter);
                    writer.WriteString("condition", ConditionName(transition.Condition));
                    writer.WriteNumber("value", transition.Value);
                    writer.WriteEndObject();
                }

                writer.WriteEndArray();
            }

            writer.WriteEndObject();
        }

        return System.Text.Encoding.UTF8.GetString(stream.ToArray()) + "\n";
    }

    private static void Validate(SpriteAnimationData data)
    {
        if (data.FrameWidth <= 0 || data.FrameHeight <= 0)
        {
            throw new InvalidOperationException("Sprite animation frame size must be positive.");
        }

        if (data.Spacing < 0 || data.Margin < 0)
        {
            throw new InvalidOperationException("Sprite animation spacing and margin cannot be negative.");
        }

        if (data.Clips.Count == 0)
        {
            throw new InvalidOperationException("Sprite animation needs at least one clip.");
        }

        HashSet<string> names = new(StringComparer.Ordinal);
        foreach (SpriteAnimationClipData clip in data.Clips)
        {
            if (string.IsNullOrWhiteSpace(clip.Name) || clip.Name != clip.Name.Trim())
            {
                throw new InvalidOperationException("Sprite animation clip names cannot be empty or padded.");
            }

            if (!names.Add(clip.Name))
            {
                throw new InvalidOperationException("Sprite animation clip name '" + clip.Name + "' is used twice.");
            }

            if (clip.Frames.Count == 0 || clip.Frames.Any(frame => frame < 0))
            {
                throw new InvalidOperationException(
                    "Sprite animation clip '" + clip.Name + "' needs non-negative frame indices.");
            }

            if (!double.IsFinite(clip.FramesPerSecond) || clip.FramesPerSecond <= 0.0)
            {
                throw new InvalidOperationException(
                    "Sprite animation clip '" + clip.Name + "' framesPerSecond must be finite and positive.");
            }
        }
    }
    private static string ConditionName(SpriteAnimationTransitionCondition condition)
    {
        return condition switch
        {
            SpriteAnimationTransitionCondition.Greater => "greater",
            SpriteAnimationTransitionCondition.Less => "less",
            SpriteAnimationTransitionCondition.Equal => "equal",
            SpriteAnimationTransitionCondition.NotEqual => "notEqual",
            _ => throw new InvalidOperationException("Unknown sprite animation transition condition.")
        };
    }

}
