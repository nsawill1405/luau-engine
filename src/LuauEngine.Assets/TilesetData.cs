namespace LuauEngine.Assets;

public sealed record TilesetData(
    AssetId? Texture,
    int TileWidth,
    int TileHeight,
    int Spacing,
    int Margin);
