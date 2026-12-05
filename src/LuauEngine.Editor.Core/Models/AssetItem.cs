using LuauEngine.Assets;

namespace LuauEngine.Editor.Core.Models;

public sealed class AssetItem
{
    public AssetItem(AssetId id, AssetType kind, string name, string assetType, string path)
    {
        Id = id;
        Kind = kind;
        Name = name;
        AssetType = assetType;
        Path = path;
    }

    public AssetId Id { get; }

    public AssetType Kind { get; }

    public string Name { get; }

    public string AssetType { get; }

    public string Path { get; }
}
