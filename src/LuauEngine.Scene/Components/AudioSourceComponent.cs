namespace LuauEngine.Scene;

public sealed class AudioSourceComponent : EngineComponent
{
    public string ClipAssetId { get; set; } = string.Empty;

    public double Volume { get; set; } = 1.0;

    public double Pitch { get; set; } = 1.0;

    public bool Loop { get; set; }

    public bool PlayOnStart { get; set; }

    public bool Spatial { get; set; } = true;

    public double MinDistance { get; set; } = 1.0;

    public double MaxDistance { get; set; } = 50.0;

    public int Priority { get; set; } = 128;

    public override EngineComponent Clone()
    {
        return new AudioSourceComponent
        {
            ClipAssetId = ClipAssetId,
            Volume = Volume,
            Pitch = Pitch,
            Loop = Loop,
            PlayOnStart = PlayOnStart,
            Spatial = Spatial,
            MinDistance = MinDistance,
            MaxDistance = MaxDistance,
            Priority = Priority
        };
    }
}
