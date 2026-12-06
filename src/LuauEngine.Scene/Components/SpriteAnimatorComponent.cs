using System.Text.Json.Serialization;

namespace LuauEngine.Scene;

// plays a named clip from a .spriteanim atlas; runtime fields are ignored by scene serialization
public sealed class SpriteAnimatorComponent : EngineComponent
{
    public string AnimationAssetId { get; set; } = string.Empty;

    public string InitialClip { get; set; } = string.Empty;

    public bool AutoPlay { get; set; } = true;

    public double Speed { get; set; } = 1.0;

    public int SortingOrder { get; set; }

    [JsonIgnore]
    public string ActiveClip { get; set; } = string.Empty;

    [JsonIgnore]
    public string ActiveState { get; set; } = string.Empty;

    [JsonIgnore]
    public Dictionary<string, double> RuntimeParameters { get; } = new(StringComparer.Ordinal);

    [JsonIgnore]
    public double ActiveClipTime { get; set; }

    [JsonIgnore]
    public int ActiveFrame { get; set; }

    [JsonIgnore]
    public bool RuntimePlaying { get; set; }

    [JsonIgnore]
    public string FinishedClip { get; set; } = string.Empty;

    public override EngineComponent Clone()
    {
        return new SpriteAnimatorComponent
        {
            AnimationAssetId = AnimationAssetId,
            InitialClip = InitialClip,
            AutoPlay = AutoPlay,
            Speed = Speed,
            SortingOrder = SortingOrder
        };
    }
}
