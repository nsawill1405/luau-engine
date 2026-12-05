using LuauEngine.Scene;

namespace LuauEngine.Mcp.Views;

public static class AudioViewBuilder
{
    public static AudioSourceView BuildSource(AudioSourceComponent source)
    {
        return new AudioSourceView(
            source.ClipAssetId,
            source.Volume,
            source.Pitch,
            source.Loop,
            source.PlayOnStart,
            source.Spatial,
            source.MinDistance,
            source.MaxDistance,
            source.Priority);
    }
}
