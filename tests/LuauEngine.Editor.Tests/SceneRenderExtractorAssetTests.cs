using LuauEngine.Assets;
using LuauEngine.Rendering;
using LuauEngine.Scene;
using Xunit;
using SceneVector3 = LuauEngine.Scene.Vector3;
using Vector2 = System.Numerics.Vector2;
using Vector3 = System.Numerics.Vector3;
using Vector4 = System.Numerics.Vector4;

namespace LuauEngine.Editor.Tests;

public sealed class SceneRenderExtractorAssetTests
{
    private const int Width = 160;
    private const int Height = 90;
    private const string TexturePath = "assets/textures/crate.png";
    private const string SpritePath = "assets/textures/sign.png";
    private const string MeshPath = "assets/meshes/tri.obj";
    private const string MaterialPath = "assets/materials/crate.material";
    private const string TriangleObj = "v 0 0 0\nv 1 0 0\nv 0 1 0\nf 1 2 3\n";

    [Fact]
    public void MeshAndMaterialResolveColorAndTexture()
    {
        using TempAssetProject project = new();
        AssetDatabase assets = CreateProjectWithMaterial(
            project,
            "#FF0000",
            out AssetId meshId,
            out AssetId materialId);
        assets.TryGetId(TexturePath, out AssetId textureId);
        SceneDocument document = new();
        SceneObject crate = RenderTestScene.AddObject(document, "Crate", SceneVector3.Zero);
        crate.AddComponent(new MeshRendererComponent
        {
            MeshAssetId = meshId.ToString(),
            MaterialAssetId = materialId.ToString()
        });

        RenderFrameRequest request = SceneRenderExtractor.Extract(document, assets, null, Width, Height, false);

        RenderItem item = Assert.Single(request.Items);
        Assert.Equal(meshId, item.MeshKey);
        Assert.Equal(3, item.Mesh.Indices.Length);
        Assert.Equal(new Vector4(1f, 0f, 0f, 1f), item.BaseColor);
        Assert.Equal(textureId, item.TextureKey);
        Assert.NotNull(item.Texture);
        Assert.Equal(4, item.Texture.Width);
        Assert.Empty(request.Warnings);
    }

    [Fact]
    public void MissingMaterialAssetFallsBackToGreyWithWarning()
    {
        using TempAssetProject project = new();
        AssetDatabase assets = new(project.RootPath);
        assets.Refresh();
        SceneDocument document = new();
        SceneObject crate = RenderTestScene.AddObject(document, "Crate", SceneVector3.Zero);
        string unknownId = Guid.NewGuid().ToString("D");
        crate.AddComponent(new MeshRendererComponent { MaterialAssetId = unknownId });

        RenderFrameRequest request = SceneRenderExtractor.Extract(document, assets, null, Width, Height, false);

        Assert.Equal(SceneRenderExtractor.DefaultBaseColor, Assert.Single(request.Items).BaseColor);
        Assert.Contains(request.Warnings, warning => warning.Contains("could not load material asset " + unknownId));
    }

    [Fact]
    public void SpriteSizeComesFromPixelsAndKeepsSortingOrder()
    {
        using TempAssetProject project = new();
        WritePng(project, "textures/sign.png", 200, 100);
        AssetDatabase assets = new(project.RootPath);
        assets.Refresh();
        assets.TryGetId(SpritePath, out AssetId spriteId);
        SceneDocument document = new();
        SceneObject sign = RenderTestScene.AddObject(document, "Sign", new SceneVector3(0.0, 2.0, 0.0));
        sign.AddComponent(new SpriteRendererComponent { SpriteAssetId = spriteId.ToString(), SortingOrder = 7 });

        RenderFrameRequest request = SceneRenderExtractor.Extract(document, assets, null, Width, Height, false);

        RenderSprite sprite = Assert.Single(request.Sprites);
        Assert.Equal(new Vector2(2f, 1f), sprite.SizeWorldUnits);
        Assert.Equal(7, sprite.SortingOrder);
        Assert.Equal(spriteId, sprite.TextureKey);
        Assert.Equal(new Vector3(0f, 2f, 0f), sprite.World.Translation);
        Assert.Empty(request.Warnings);
    }

    [Fact]
    public void MissingSpriteUsesMagentaPlaceholderWithWarning()
    {
        SceneDocument document = new();
        SceneObject hud = RenderTestScene.AddObject(document, "HUD", SceneVector3.Zero);
        hud.AddComponent(new SpriteRendererComponent { SortingOrder = 3 });

        RenderFrameRequest request = SceneRenderExtractor.Extract(document, null, null, Width, Height, false);

        RenderSprite sprite = Assert.Single(request.Sprites);
        Assert.Same(SceneRenderExtractor.MissingSpriteTexture, sprite.Texture);
        Assert.Equal(new byte[] { 255, 0, 255, 255 }, sprite.Texture.Rgba8);
        Assert.Equal(new Vector2(0.01f, 0.01f), sprite.SizeWorldUnits);
        Assert.Equal(3, sprite.SortingOrder);
        Assert.Contains("magenta placeholder", Assert.Single(request.Warnings));
    }

    [Fact]
    public void AssetIdWithoutProjectWarns()
    {
        SceneDocument document = new();
        SceneObject crate = RenderTestScene.AddObject(document, "Crate", SceneVector3.Zero);
        crate.AddComponent(new MeshRendererComponent { MeshAssetId = Guid.NewGuid().ToString("D") });

        RenderFrameRequest request = SceneRenderExtractor.Extract(document, null, null, Width, Height, false);

        Assert.Contains("no asset project is loaded", Assert.Single(request.Warnings));
    }

    private static AssetDatabase CreateProjectWithMaterial(
        TempAssetProject project,
        string baseColor,
        out AssetId meshId,
        out AssetId materialId)
    {
        WritePng(project, "textures/crate.png", 4, 2);
        project.WriteAsset("meshes/tri.obj", TriangleObj);
        AssetDatabase assets = new(project.RootPath);
        assets.Refresh();
        assets.TryGetId(TexturePath, out AssetId textureId);
        string material =
            "{ \"formatVersion\": 1, \"baseColor\": \"" + baseColor + "\", \"baseTexture\": \"" + textureId +
            "\", \"roughness\": 0.5, \"metallic\": 0 }";
        project.WriteAsset("materials/crate.material", material);
        assets.Refresh();
        assets.TryGetId(MeshPath, out meshId);
        assets.TryGetId(MaterialPath, out materialId);
        return assets;
    }

    private static void WritePng(TempAssetProject project, string relativePath, int width, int height)
    {
        byte[] pixels = new byte[width * height * 4];
        Array.Fill(pixels, byte.MaxValue);
        RenderedFrame frame = new(width, height, pixels);
        PngFile.Write(frame, Path.Combine(project.AssetsPath, relativePath));
    }
}
