using System.Text.Json.Serialization;

namespace LuauEngine.Scene;

// row-major grid over the object's local xy plane; tile zero is empty and positive ids index the tileset atlas
public sealed class TilemapComponent : EngineComponent
{
    private int[] tiles = Array.Empty<int>();

    public string TilesetAssetId { get; set; } = string.Empty;

    public int Width { get; set; } = 16;

    public int Height { get; set; } = 16;

    public double CellSize { get; set; } = 1.0;

    public int SortingOrder { get; set; }

    public bool CollisionEnabled { get; set; } = true;

    public int CollisionLayer { get; set; } = 0;

    public uint CollisionMask { get; set; } = uint.MaxValue;

    public int[] Tiles
    {
        get => tiles;
        set => tiles = value ?? Array.Empty<int>();
    }

    [JsonIgnore]
    public int TilesVersion { get; private set; }

    public int GetTile(int x, int y)
    {
        if (!IsInside(x, y))
        {
            return 0;
        }

        return Tiles[(y * Width) + x];
    }

    public void SetTile(int x, int y, int tileId)
    {
        if (!IsInside(x, y))
        {
            throw new ArgumentOutOfRangeException(nameof(x), "Tile coordinate is outside the tilemap.");
        }

        if (tileId < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(tileId), "Tile id cannot be negative.");
        }

        int index = (y * Width) + x;
        if (Tiles[index] == tileId)
        {
            return;
        }

        Tiles[index] = tileId;
        TilesVersion++;
    }

    public void Resize(int width, int height)
    {
        if (width <= 0 || height <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(width), "Tilemap size must be positive.");
        }

        int[] resized = new int[width * height];
        int copyWidth = Math.Min(Width, width);
        int copyHeight = Math.Min(Height, height);
        for (int y = 0; y < copyHeight; y++)
        {
            for (int x = 0; x < copyWidth; x++)
            {
                resized[(y * width) + x] = GetTile(x, y);
            }
        }

        Width = width;
        Height = height;
        Tiles = resized;
        TilesVersion++;
    }

    public bool IsInside(int x, int y)
    {
        return x >= 0 && y >= 0 && x < Width && y < Height;
    }

    public override EngineComponent Clone()
    {
        return new TilemapComponent
        {
            TilesetAssetId = TilesetAssetId,
            Width = Width,
            Height = Height,
            CellSize = CellSize,
            SortingOrder = SortingOrder,
            CollisionEnabled = CollisionEnabled,
            CollisionLayer = CollisionLayer,
            CollisionMask = CollisionMask,
            Tiles = Tiles.ToArray()
        };
    }
}
