namespace LuauEngine.Mcp.Views;

public sealed record TilemapView(
    string TilesetAssetId,
    int Width,
    int Height,
    double CellSize,
    int SortingOrder,
    bool CollisionEnabled,
    int CollisionLayer,
    uint CollisionMask,
    int[] Tiles) : ComponentView;
