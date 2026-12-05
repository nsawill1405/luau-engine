using LuauEngine.Assets;

namespace LuauEngine.Audio;

public static class AssetClipResolver
{
    public static Func<string, AudioClipData> Create(AssetDatabase database)
    {
        ArgumentNullException.ThrowIfNull(database);
        return assetId => database.Load<AudioClipData>(AssetId.Parse(assetId));
    }
}
