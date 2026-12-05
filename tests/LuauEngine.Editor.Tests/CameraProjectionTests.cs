using LuauEngine.Rendering;
using LuauEngine.Scene;
using Xunit;
using Matrix4x4 = System.Numerics.Matrix4x4;
using SceneVector3 = LuauEngine.Scene.Vector3;
using Vector3 = System.Numerics.Vector3;
using Vector4 = System.Numerics.Vector4;

namespace LuauEngine.Editor.Tests;

public sealed class CameraProjectionTests
{
    private const int Width = 200;
    private const int Height = 100;
    private const int Precision = 4;

    [Fact]
    public void ProjectionFieldsRoundTrip()
    {
        SceneDocument scene = new();
        CameraComponent camera = new() { Projection = CameraProjection.Orthographic, OrthographicSize = 7.5 };
        scene.CreateObject("Camera").AddComponent(camera);

        string json = SceneSerializer.Serialize(scene);
        CameraComponent loaded = SceneSerializer.Deserialize(json).Objects[0].GetComponent<CameraComponent>()!;

        Assert.Contains("\"projection\": \"orthographic\"", json);
        Assert.Equal(CameraProjection.Orthographic, loaded.Projection);
        Assert.Equal(7.5, loaded.OrthographicSize);
    }

    [Fact]
    public void SceneWithoutProjectionFieldsLoadsAsPerspective()
    {
        string json = """
            {
              "formatVersion": 1,
              "objects": [
                {
                  "id": "10340518-6f35-4580-9ccd-986b75942a97",
                  "parentId": null,
                  "name": "Main Camera",
                  "components": [
                    {
                      "type": "camera",
                      "version": 1,
                      "data": { "fieldOfViewDegrees": 50, "nearClip": 0.1, "farClip": 100 }
                    }
                  ]
                }
              ]
            }
            """;

        CameraComponent camera = SceneSerializer.Deserialize(json).Objects[0].GetComponent<CameraComponent>()!;

        Assert.Equal(CameraProjection.Perspective, camera.Projection);
        Assert.Equal(5.0, camera.OrthographicSize);
        Assert.Equal(50.0, camera.FieldOfViewDegrees);
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(-2.0)]
    [InlineData(double.NaN)]
    public void RejectsBadOrthographicSize(double size)
    {
        SceneDocument scene = new();
        scene.CreateObject("Camera").AddComponent(new CameraComponent { OrthographicSize = size });

        SceneSerializationException exception = Assert.Throws<SceneSerializationException>(
            () => SceneValidator.Validate(scene));

        Assert.Contains("orthographic size", exception.Message);
    }

    [Fact]
    public void RejectsUndefinedProjection()
    {
        SceneDocument scene = new();
        scene.CreateObject("Camera").AddComponent(new CameraComponent { Projection = (CameraProjection)7 });

        SceneSerializationException exception = Assert.Throws<SceneSerializationException>(
            () => SceneValidator.Validate(scene));

        Assert.Contains("camera projection", exception.Message);
    }

    [Fact]
    public void OrthographicCameraShowsTwiceTheSizeVertically()
    {
        SceneDocument document = new();
        SceneObject cameraObject = RenderTestScene.AddObject(document, "Camera", new SceneVector3(2.0, 1.0, -10.0));
        CameraComponent camera = new() { Projection = CameraProjection.Orthographic, OrthographicSize = 4.0 };
        cameraObject.AddComponent(camera);

        RenderFrameRequest request = SceneRenderExtractor.Extract(document, null, null, Width, Height, drawGrid: false);

        Matrix4x4 viewProjection = request.Camera.View * request.Camera.Projection;
        Vector4 topEdge = Vector4.Transform(new Vector4(2f, 5f, 0f, 1f), viewProjection);
        Vector4 rightEdge = Vector4.Transform(new Vector4(10f, 1f, 30f, 1f), viewProjection);
        Assert.Equal(1f, topEdge.W, Precision);
        Assert.Equal(1f, topEdge.Y, Precision);
        Assert.Equal(1f, rightEdge.X, Precision);
        Assert.Equal(0f, rightEdge.Y, Precision);
        Assert.Equal(new Vector3(2f, 1f, -10f), request.Camera.Position);
    }
}
