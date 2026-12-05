using LuauEngine.Assets;
using LuauEngine.Audio;

namespace LuauEngine.Gameplay;

public static class AudioClipResolvers
{
    // without an asset project there is nothing to load, so any clip reference is an error
    public static Func<string, AudioClipData> For(AssetDatabase? assets)
    {
        if (assets is not null)
        {
            return AssetClipResolver.Create(assets);
        }

        return assetId => throw new InvalidOperationException(
            "Audio clip '" + assetId + "' cannot load because no asset project was found.");
    }
}
