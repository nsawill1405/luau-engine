using LuauEngine.Assets;

namespace LuauEngine.Editor.Core.Models;

public sealed class AssetItem
{
    public AssetItem(AssetId id, string name, string assetType, string path)
    {
        Id = id;
        Name = name;
        AssetType = assetType;
        Path = path;
    }

    public AssetId Id { get; }

    public string Name { get; }

    public string AssetType { get; }

    public string Path { get; }
}
