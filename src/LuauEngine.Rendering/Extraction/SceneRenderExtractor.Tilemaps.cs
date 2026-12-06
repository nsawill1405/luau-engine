using LuauEngine.Assets;
using LuauEngine.Scene;
using Matrix4x4 = System.Numerics.Matrix4x4;
using Vector2 = System.Numerics.Vector2;
using Vector4 = System.Numerics.Vector4;

namespace LuauEngine.Rendering;

public static partial class SceneRenderExtractor
{
    private const string TilesetKind = "tileset";

    private static List<RenderSprite> ExtractTilemaps(ExtractionContext context)
    {
        List<RenderSprite> sprites = new();
        foreach (Entity entity in context.Entities)
        {
            if (!context.World.TryGetComponent(entity, out TilemapComponent? tilemap) || !IsDrawable(context, entity))
            {
                continue;
            }

            string objectName = context.NameOf(entity);
            if (!context.Assets.TryLoad(
                    TilesetKind,
                    tilemap.TilesetAssetId,
                    out AssetId tilesetId,
                    out TilesetData tileset,
                    out string tilesetProblem))
            {
                context.Warn(objectName, tilesetProblem, "the tilemap is not drawn");
                continue;
            }

            if (tileset.Texture is not AssetId textureId)
            {
                context.Warn(objectName, "uses a tileset with no texture", "the tilemap is not drawn");
                continue;
            }

            if (!context.Assets.TryLoad("texture", textureId, out TextureData texture, out string textureProblem))
            {
                context.Warn(objectName, textureProblem, "the tilemap is not drawn");
                continue;
            }

            int columns = TileColumns(tileset, texture.Width);
            int rows = TileRows(tileset, texture.Height);
            int tileCount = columns * rows;
            if (tileCount <= 0)
            {
                context.Warn(objectName, "uses a tileset smaller than one tile", "the tilemap is not drawn");
                continue;
            }

            WorldPose pose = context.Poses[entity];
            float cellWidth = (float)tilemap.CellSize;
            float centerX = (tilemap.Width - 1) * 0.5f;
            float centerY = (tilemap.Height - 1) * 0.5f;
            for (int y = 0; y < tilemap.Height; y++)
            {
                for (int x = 0; x < tilemap.Width; x++)
                {
                    int tileId = tilemap.GetTile(x, y);
                    if (tileId == 0)
                    {
                        continue;
                    }

                    if (tileId > tileCount)
                    {
                        context.Warn(
                            objectName,
                            "has tile id " + tileId + " outside its tileset",
                            "that cell is not drawn");
                        continue;
                    }

                    int atlasIndex = tileId - 1;
                    int tileColumn = atlasIndex % columns;
                    int tileRow = atlasIndex / columns;
                    Vector4 sourceRect = TileSourceRect(tileset, texture, tileColumn, tileRow);
                    float localX = (x - centerX) * cellWidth;
                    float localY = (y - centerY) * cellWidth;
                    Matrix4x4 local = Matrix4x4.CreateTranslation(localX, localY, 0f);
                    Matrix4x4 world = local * pose.World;
                    RenderSprite sprite = new(
                        textureId,
                        texture,
                        world,
                        tilemap.SortingOrder,
                        new Vector2(cellWidth, cellWidth))
                    {
                        SourceRect = sourceRect
                    };
                    sprites.Add(sprite);
                }
            }
        }

        return sprites;
    }

    internal static int TileColumns(TilesetData tileset, int textureWidth)
    {
        int stride = tileset.TileWidth + tileset.Spacing;
        if (stride <= 0 || textureWidth < tileset.Margin + tileset.TileWidth)
        {
            return 0;
        }

        return 1 + ((textureWidth - tileset.Margin - tileset.TileWidth) / stride);
    }

    internal static int TileRows(TilesetData tileset, int textureHeight)
    {
        int stride = tileset.TileHeight + tileset.Spacing;
        if (stride <= 0 || textureHeight < tileset.Margin + tileset.TileHeight)
        {
            return 0;
        }

        return 1 + ((textureHeight - tileset.Margin - tileset.TileHeight) / stride);
    }

    private static Vector4 TileSourceRect(TilesetData tileset, TextureData texture, int column, int row)
    {
        float x = tileset.Margin + (column * (tileset.TileWidth + tileset.Spacing));
        float top = tileset.Margin + (row * (tileset.TileHeight + tileset.Spacing));
        float u = x / texture.Width;
        float width = (float)tileset.TileWidth / texture.Width;
        float height = (float)tileset.TileHeight / texture.Height;
        float v = 1f - ((top + tileset.TileHeight) / texture.Height);
        return new Vector4(u, v, width, height);
    }
}
