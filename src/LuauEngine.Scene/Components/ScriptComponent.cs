using System.Text.Json.Serialization;

namespace LuauEngine.Scene;

public sealed class ScriptComponent : EngineComponent
{
    public string ScriptAssetId { get; set; } = string.Empty;

    public ScriptRunOn RunOn { get; set; } = ScriptRunOn.Authority;

    [JsonIgnore]
    public Dictionary<string, ScriptFieldValue> Properties { get; private set; } = new(StringComparer.Ordinal);

    // serialized only when non-empty; null on read means no overrides
    [JsonInclude]
    [JsonPropertyName("properties")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<string, ScriptFieldValue>? SerializedProperties
    {
        get => Properties.Count > 0 ? Properties : null;
        private set => Properties = value ?? new Dictionary<string, ScriptFieldValue>(StringComparer.Ordinal);
    }

    public override EngineComponent Clone()
    {
        var clone = new ScriptComponent
        {
            ScriptAssetId = ScriptAssetId,
            RunOn = RunOn
        };
        foreach (KeyValuePair<string, ScriptFieldValue> entry in Properties)
        {
            clone.Properties[entry.Key] = entry.Value.Clone();
        }

        return clone;
    }
}
