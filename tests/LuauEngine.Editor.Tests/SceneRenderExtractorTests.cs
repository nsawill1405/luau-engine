using LuauEngine.Rendering;
using LuauEngine.Scene;
using Xunit;
using Quaternion = System.Numerics.Quaternion;
using SceneVector3 = LuauEngine.Scene.Vector3;
using Vector3 = System.Numerics.Vector3;
using Vector4 = System.Numerics.Vector4;

namespace LuauEngine.Editor.Tests;

public sealed class SceneRenderExtractorTests
{
    private const int Width = 160;
    private const int Height = 90;
    private const int Precision = 4;

    [Fact]
    public void WorldMatricesIncludeTheParentChain()
    {
        SceneDocument document = new();
        SceneObject parent = RenderTestScene.AddObject(document, "Parent", new SceneVector3(1.0, 0.0, 0.0));
        TransformComponent parentTransform = RenderTestScene.TransformOf(parent);
        parentTransform.RotationDegrees = new SceneVector3(0.0, 90.0, 0.0);
        parentTransform.Scale = new SceneVector3(2.0, 2.0, 2.0);
        SceneObject child = RenderTestScene.AddObject(document, "Child", new SceneVector3(0.0, 0.0, 1.0), parent.Id);
        child.AddComponent(new MeshRendererComponent());

        RenderFrameRequest request = Extract(document);

        RenderItem item = Assert.Single(request.Items);
        Vector3 origin = Vector3.Transform(Vector3.Zero, item.World);
        Vector3 unitX = Vector3.Transform(Vector3.UnitX, item.World);
        AssertClose(new Vector3(3f, 0f, 0f), origin);
        AssertClose(new Vector3(3f, 0f, -2f), unitX);
    }

    [Fact]
    public void MissingMeshUsesBuiltInCubeAndWarns()
    {
        SceneDocument document = new();
        SceneObject crate = RenderTestScene.AddObject(document, "Crate", SceneVector3.Zero);
        crate.AddComponent(new MeshRendererComponent());

        RenderFrameRequest request = Extract(document);

        RenderItem item = Assert.Single(request.Items);
        Assert.Same(BuiltInMeshes.Cube, item.Mesh);
        Assert.Same(BuiltInMeshes.CubeKey, item.MeshKey);
        Assert.Equal(SceneRenderExtractor.DefaultBaseColor, item.BaseColor);
        Assert.Null(item.Texture);
        string warning = Assert.Single(request.Warnings);
        Assert.Contains("'Crate' has no mesh asset", warning);
        Assert.Contains("built-in cube", warning);
    }

    [Fact]
    public void InvalidMeshIdWarnsWithTheId()
    {
        SceneDocument document = new();
        SceneObject crate = RenderTestScene.AddObject(document, "Crate", SceneVector3.Zero);
        crate.AddComponent(new MeshRendererComponent { MeshAssetId = "not-a-guid" });

        RenderFrameRequest request = Extract(document);

        Assert.Same(BuiltInMeshes.Cube, Assert.Single(request.Items).Mesh);
        Assert.Contains("invalid mesh asset id 'not-a-guid'", Assert.Single(request.Warnings));
    }

    [Fact]
    public void NoCameraUsesDefaultCameraLookingAtOrigin()
    {
        SceneDocument document = new();

        RenderFrameRequest request = Extract(document);

        Assert.Equal(SceneRenderExtractor.DefaultCameraPosition, request.Camera.Position);
        System.Numerics.Matrix4x4 viewProjection = request.Camera.View * request.Camera.Projection;
        Vector4 clip = Vector4.Transform(new Vector4(Vector3.Zero, 1f), viewProjection);
        Assert.True(clip.W > 0f);
        Assert.Equal(0f, clip.X / clip.W, Precision);
        Assert.Equal(0f, clip.Y / clip.W, Precision);
    }

    [Fact]
    public void FirstCameraInDocumentOrderIsUsed()
    {
        SceneDocument document = new();
        SceneObject first = RenderTestScene.AddObject(document, "First", new SceneVector3(1.0, 2.0, 3.0));
        first.AddComponent(new CameraComponent());
        SceneObject second = RenderTestScene.AddObject(document, "Second", new SceneVector3(9.0, 9.0, 9.0));
        second.AddComponent(new CameraComponent());

        RenderFrameRequest request = Extract(document);

        AssertClose(new Vector3(1f, 2f, 3f), request.Camera.Position);
    }

    [Fact]
    public void OverrideCameraWins()
    {
        SceneDocument document = new();
        SceneObject camera = RenderTestScene.AddObject(document, "Camera", new SceneVector3(1.0, 2.0, 3.0));
        camera.AddComponent(new CameraComponent());
        RenderCamera overrideCamera = RenderCamera.Perspective(
            new Vector3(5f, 5f, 5f),
            Quaternion.Identity,
            45f,
            1f,
            0.1f,
            10f);

        RenderFrameRequest request = SceneRenderExtractor.Extract(document, null, overrideCamera, Width, Height, true);

        Assert.Same(overrideCamera, request.Camera);
        Assert.True(request.DrawGrid);
    }

    [Fact]
    public void LightsExtractFirstSunAndPointLights()
    {
        SceneDocument document = new();
        SceneObject sun = RenderTestScene.AddObject(document, "Sun", SceneVector3.Zero);
        RenderTestScene.TransformOf(sun).RotationDegrees = new SceneVector3(90.0, 0.0, 0.0);
        sun.AddComponent(new LightComponent { Kind = LightKind.Directional, Color = "#FF8000", Intensity = 0.5 });
        SceneObject extraSun = RenderTestScene.AddObject(document, "Extra Sun", SceneVector3.Zero);
        extraSun.AddComponent(new LightComponent { Kind = LightKind.Directional });
        SceneObject lamp = RenderTestScene.AddObject(document, "Lamp", new SceneVector3(1.0, 2.0, 3.0));
        lamp.AddComponent(new LightComponent { Kind = LightKind.Point, Color = "#00FF00", Intensity = 4.0 });

        RenderFrameRequest request = Extract(document);

        DirectionalLight? directional = request.Lights.Sun;
        Assert.NotNull(directional);
        AssertClose(new Vector3(0f, -1f, 0f), directional.Direction);
        AssertClose(new Vector3(1f, 128f / 255f, 0f), directional.Color);
        Assert.Equal(0.5f, directional.Intensity);
        PointLight point = Assert.Single(request.Lights.Points);
        AssertClose(new Vector3(1f, 2f, 3f), point.Position);
        AssertClose(new Vector3(0f, 1f, 0f), point.Color);
        Assert.Equal(20f, point.Radius, Precision);
        float ambient = SceneRenderExtractor.AmbientLevel;
        AssertClose(new Vector3(ambient, ambient, ambient), request.Lights.AmbientColor);
        Assert.Contains(request.Warnings, warning => warning.Contains("'Extra Sun' is an extra directional light"));
    }

    [Fact]
    public void PointLightsPastTheLimitAreSkippedWithAWarning()
    {
        SceneDocument document = new();
        for (int index = 0; index <= RenderLights.MaxPointLights; index++)
        {
            SceneObject lamp = RenderTestScene.AddObject(document, "Lamp " + index, SceneVector3.Zero);
            lamp.AddComponent(new LightComponent { Kind = LightKind.Point });
        }

        RenderFrameRequest request = Extract(document);

        Assert.Equal(RenderLights.MaxPointLights, request.Lights.Points.Count);
        Assert.Contains(request.Warnings, warning => warning.Contains("point light limit"));
    }

    [Fact]
    public void ZeroScaleObjectsAreSkippedWithAWarning()
    {
        SceneDocument document = new();
        SceneObject flat = RenderTestScene.AddObject(document, "Flat", SceneVector3.Zero);
        RenderTestScene.TransformOf(flat).Scale = new SceneVector3(1.0, 0.0, 1.0);
        flat.AddComponent(new MeshRendererComponent());

        RenderFrameRequest request = Extract(document);

        Assert.Empty(request.Items);
        Assert.Contains("'Flat' has a zero scale", Assert.Single(request.Warnings));
    }

    [Fact]
    public void StarterSceneExtractsGroundPlayerAndPlaceholderSprite()
    {
        SceneDocument document = LuauEngine.Editor.Core.Services.StarterSceneFactory.Create();

        RenderFrameRequest request = Extract(document);

        Assert.Equal(2, request.Items.Count);
        RenderSprite sprite = Assert.Single(request.Sprites);
        Assert.Same(SceneRenderExtractor.MissingSpriteTexture, sprite.Texture);
        Assert.NotNull(request.Lights.Sun);
        Assert.Equal(3, request.Warnings.Count);
    }

    private static RenderFrameRequest Extract(SceneDocument document)
    {
        return SceneRenderExtractor.Extract(document, null, null, Width, Height, false);
    }

    private static void AssertClose(Vector3 expected, Vector3 actual)
    {
        Assert.Equal(expected.X, actual.X, Precision);
        Assert.Equal(expected.Y, actual.Y, Precision);
        Assert.Equal(expected.Z, actual.Z, Precision);
    }
}
