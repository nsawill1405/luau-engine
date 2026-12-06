namespace LuauEngine.Assets;

internal static class AssetTypes
{
    private static readonly Dictionary<string, AssetType> ByExtension = new(StringComparer.OrdinalIgnoreCase)
    {
        [".luau"] = AssetType.Script,
        [".scene"] = AssetType.Scene,
        [".png"] = AssetType.Texture,
        [".obj"] = AssetType.Mesh,
        [".gltf"] = AssetType.Mesh,
        [".glb"] = AssetType.Mesh,
        [".wav"] = AssetType.Audio,
        [".material"] = AssetType.Material,
        [".shader"] = AssetType.Shader,
        [".post"] = AssetType.PostEffect,
        [".prefab"] = AssetType.Prefab,
        [".inputmap"] = AssetType.InputMap,
        [".tileset"] = AssetType.Tileset,
        [".spriteanim"] = AssetType.SpriteAnimation
    };

    internal static bool TryFromPath(string path, out AssetType type)
    {
        return ByExtension.TryGetValue(Path.GetExtension(path), out type);
    }

    internal static string ToImporterName(AssetType type)
    {
        return type.ToString().ToLowerInvariant();
    }

    internal static bool TryFromImporterName(string importer, out AssetType type)
    {
        return Enum.TryParse(importer, ignoreCase: true, out type) && Enum.IsDefined(type);
    }
}
