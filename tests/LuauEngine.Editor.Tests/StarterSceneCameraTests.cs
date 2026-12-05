using System.Numerics;
using LuauEngine.Editor.Core.Services;
using LuauEngine.Rendering;
using LuauEngine.Scene;
using Xunit;
using Vector3 = System.Numerics.Vector3;

namespace LuauEngine.Editor.Tests;

public sealed class StarterSceneCameraTests
{
    private const int Width = 1280;
    private const int Height = 720;
    private const int Precision = 4;

    [Fact]
    public void StarterCameraLooksAtTheOrigin()
    {
        SceneDocument document = StarterSceneFactory.Create();

        RenderFrameRequest request = SceneRenderExtractor.Extract(document, null, null, Width, Height, false);

        Matrix4x4 viewProjection = request.Camera.View * request.Camera.Projection;
        Vector4 clip = Vector4.Transform(new Vector4(Vector3.Zero, 1f), viewProjection);
        Assert.True(clip.W > 0f);
        Assert.Equal(0f, clip.X / clip.W, Precision);
        Assert.Equal(0f, clip.Y / clip.W, Precision);
    }

    [Fact]
    public void StarterSunShinesDownOntoTheFrontOfObjects()
    {
        SceneDocument document = StarterSceneFactory.Create();

        RenderFrameRequest request = SceneRenderExtractor.Extract(document, null, null, Width, Height, false);

        DirectionalLight sun = Assert.IsType<DirectionalLight>(request.Lights.Sun);
        Assert.True(sun.Direction.Y < -0.5f);
        Assert.True(sun.Direction.Z > 0f);
    }

    [Fact]
    public void SampleStarterSceneUsesTheFactoryCameraAndSun()
    {
        string scenePath = Path.Combine(RepositoryRoot(), "samples", "starter", "assets", "scenes", "main.scene");
        SceneDocument sample = SceneSerializer.Deserialize(File.ReadAllText(scenePath));
        SceneDocument factory = StarterSceneFactory.Create();

        for (int index = 0; index < factory.Objects.Count; index++)
        {
            TransformComponent? expected = factory.Objects[index].GetComponent<TransformComponent>();
            TransformComponent? actual = sample.Objects[index].GetComponent<TransformComponent>();
            Assert.Equal(factory.Objects[index].Name, sample.Objects[index].Name);
            Assert.Equal(expected?.Position, actual?.Position);
            Assert.Equal(expected?.RotationDegrees, actual?.RotationDegrees);
            Assert.Equal(expected?.Scale, actual?.Scale);
        }
    }

    private static string RepositoryRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "LuauEngine.sln")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new DirectoryNotFoundException("Could not find LuauEngine.sln above " + AppContext.BaseDirectory + ".");
    }
}
