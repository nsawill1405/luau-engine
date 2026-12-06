using LuauEngine.Assets;

namespace LuauEngine.Editor.Core.Models;

public sealed class AssetItem
{
    private readonly string? writeValueOverride;

    public AssetItem(AssetId id, AssetType kind, string name, string assetType, string path, string? writeValue = null)
    {
        Id = id;
        Kind = kind;
        Name = name;
        AssetType = assetType;
        Path = path;
        writeValueOverride = writeValue;
    }

    // what gets written into the component field when this option is picked;
    // asset files write their guid, built-in options write their builtin: id
    public string WriteValue => writeValueOverride ?? Id.ToString();

    public AssetId Id { get; }

    public AssetType Kind { get; }

    public string Name { get; }

    public string AssetType { get; }

    public string Path { get; }
}
