using LuauEngine.Assets;
using LuauEngine.Audio;
using LuauEngine.Gameplay;
using LuauEngine.Rendering;
using LuauEngine.Scene;
using Xunit;
using SceneVector3 = LuauEngine.Scene.Vector3;
using Vector2 = System.Numerics.Vector2;
using Vector4 = System.Numerics.Vector4;

namespace LuauEngine.Editor.Tests;

public sealed class TilemapTests
{
    private const int Width = 160;
    private const int Height = 90;

    [Fact]
    public void TilemapSceneComponentRoundTrips()
    {
        SceneDocument document = new();
        SceneObject grid = RenderTestScene.AddObject(document, "Grid", SceneVector3.Zero);
        TilemapComponent tilemap = new()
        {
            TilesetAssetId = Guid.NewGuid().ToString("D"),
            Width = 2,
            Height = 2,
            CellSize = 0.5,
            SortingOrder = 4,
            CollisionEnabled = false,
            CollisionLayer = 3,
            Tiles = new[] { 1, 0, 2, 3 }
        };
        grid.AddComponent(tilemap);

        SceneDocument loaded = SceneSerializer.Deserialize(SceneSerializer.Serialize(document));
        TilemapComponent loadedTilemap = loaded.Objects[0].GetComponent<TilemapComponent>()!;

        Assert.Equal(tilemap.TilesetAssetId, loadedTilemap.TilesetAssetId);
        Assert.Equal(2, loadedTilemap.Width);
        Assert.Equal(0.5, loadedTilemap.CellSize);
        Assert.Equal(4, loadedTilemap.SortingOrder);
        Assert.False(loadedTilemap.CollisionEnabled);
        Assert.Equal(3, loadedTilemap.CollisionLayer);
        Assert.Equal(new[] { 1, 0, 2, 3 }, loadedTilemap.Tiles);
    }

    [Fact]
    public void TilemapValidationRejectsBadTileData()
    {
        SceneDocument document = new();
        SceneObject grid = RenderTestScene.AddObject(document, "Grid", SceneVector3.Zero);
        grid.AddComponent(new TilemapComponent { Width = 2, Height = 2, Tiles = new[] { 1 } });

        SceneSerializationException exception = Assert.Throws<SceneSerializationException>(
            () => SceneValidator.Validate(document));
        Assert.Contains("width times height", exception.Message);

        TilemapComponent tilemap = document.Objects[0].GetComponent<TilemapComponent>()!;
        tilemap.Tiles = new[] { 1, 0, -1, 0 };
        exception = Assert.Throws<SceneSerializationException>(() => SceneValidator.Validate(document));
        Assert.Contains("negative tile id", exception.Message);
    }

    [Fact]
    public void TilemapExtractsAtlasSpritesWithSourceRects()
    {
        using TempAssetProject project = new();
        WritePng(project, "textures/tiles.png", 32, 32);
        AssetDatabase assets = new(project.RootPath);
        assets.Refresh();
        Assert.True(assets.TryGetId("assets/textures/tiles.png", out AssetId textureId));
        project.WriteAsset(
            "tiles.tileset",
            "{\"formatVersion\":1,\"texture\":\"" + textureId +
            "\",\"tileWidth\":16,\"tileHeight\":16,\"spacing\":0,\"margin\":0}");
        assets.Refresh();
        Assert.True(assets.TryGetId("assets/tiles.tileset", out AssetId tilesetId));
        SceneDocument document = new();
        SceneObject grid = RenderTestScene.AddObject(document, "Grid", new SceneVector3(2.0, 3.0, 0.0));
        grid.AddComponent(new TilemapComponent
        {
            TilesetAssetId = tilesetId.ToString(),
            Width = 2,
            Height = 2,
            CellSize = 1.0,
            Tiles = new[] { 1, 0, 0, 3 }
        });

        RenderFrameRequest request = SceneRenderExtractor.Extract(document, assets, null, Width, Height, false);

        Assert.Equal(2, request.Sprites.Count);
        RenderSprite first = request.Sprites[0];
        RenderSprite second = request.Sprites[1];
        Assert.Equal(textureId, first.TextureKey);
        Assert.Equal(new Vector2(1f, 1f), first.SizeWorldUnits);
        Assert.Equal(new Vector4(0f, 0.5f, 0.5f, 0.5f), first.SourceRect);
        Assert.Equal(new Vector4(0f, 0f, 0.5f, 0.5f), second.SourceRect);
        Assert.Equal(1.5f, first.World.Translation.X, 4);
        Assert.Equal(2.5f, first.World.Translation.Y, 4);
        Assert.Equal(2.5f, second.World.Translation.X, 4);
        Assert.Equal(3.5f, second.World.Translation.Y, 4);
        Assert.Empty(request.Warnings);
    }

    [Fact]
    public void TilemapColliderStopsAFallingBoxInPlayMode()
    {
        EcsWorld world = new();
        Entity grid = world.CreateEntity();
        world.AddComponent(grid, new NameComponent("Grid"));
        world.AddComponent(grid, new TransformComponent());
        world.AddComponent(grid, new TilemapComponent
        {
            Width = 1,
            Height = 1,
            CellSize = 1.0,
            Tiles = new[] { 1 }
        });
        Entity box = world.CreateEntity();
        world.AddComponent(box, new NameComponent("Box"));
        world.AddComponent(box, new TransformComponent { Position = new SceneVector3(0.0, 2.0, 0.0) });
        world.AddComponent(box, new BoxCollider2DComponent { Size = new LuauEngine.Scene.Vector2(1.0, 1.0) });
        world.AddComponent(box, new Rigidbody2DComponent { BodyType = RigidbodyType.Dynamic });

        Assert.True(ScenePhysicsKinds.Has2D(world));
        using PlaySession session = new(world, null, AudioOutput.Silent, _ => { });
        session.Start();
        for (int frame = 0; frame < 120; frame++)
        {
            session.Tick(1.0 / 60.0);
        }

        double y = world.GetComponent<TransformComponent>(box).Position.Y;
        Assert.InRange(y, 0.95, 1.02);
    }

    [Fact]
    public void TilemapScriptApiReadsAndWritesCells()
    {
        using ScriptTestHarness harness = new();
        Entity grid = harness.AddEntity("Grid");
        harness.World.AddComponent(grid, new TilemapComponent
        {
            Width = 2,
            Height = 2,
            Tiles = new[] { 0, 0, 0, 0 }
        });
        string scriptId = harness.AddScript(
            "tilemap_test.luau",
            "local S = {}\n" +
            "function S:start()\n" +
            "  tilemap.set_tile(self.entity, 1, 1, 4)\n" +
            "  local value = tilemap.get_tile(self.entity, 1, 1)\n" +
            "  log.info(tostring(value) .. ':' .. tostring(tilemap.width(self.entity)))\n" +
            "end\n" +
            "return S\n");
        harness.World.AddComponent(grid, new ScriptComponent { ScriptAssetId = scriptId });

        harness.Loop.Start();
        harness.Loop.Tick(1.0 / 60.0);
        harness.Loop.Stop();

        Assert.Equal(4, harness.World.GetComponent<TilemapComponent>(grid).GetTile(1, 1));
        Assert.Contains(harness.Logs, entry => entry.Message.Contains("4:2"));
    }

    private static void WritePng(TempAssetProject project, string relativePath, int width, int height)
    {
        byte[] pixels = new byte[width * height * 4];
        Array.Fill(pixels, byte.MaxValue);
        RenderedFrame frame = new(width, height, pixels);
        PngFile.Write(frame, Path.Combine(project.AssetsPath, relativePath));
    }
}
