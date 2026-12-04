namespace LuauEngine.Editor.Core.Models;

public sealed class AssetItem
{
    public AssetItem(string name, string assetType, string path)
    {
        Name = name;
        AssetType = assetType;
        Path = path;
    }

    public string Name { get; }

    public string AssetType { get; }

    public string Path { get; }
}
