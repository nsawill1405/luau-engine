using LuauEngine.Mcp.Tools;
using LuauEngine.Mcp.Views;
using ModelContextProtocol;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class McpComponentToolTests
{
    private const string ScenePath = "test.scene";

    [Fact]
    public void SetTransformChangesOnlyGivenValues()
    {
        using TempWorkspace workspace = new();
        string id = CreateSceneWithObject(workspace, "mesh");

        double[] position = new[] { 1.0, 2.0, 3.0 };
        double[] scale = new[] { 2.0, 2.0, 2.0 };
        SceneComponentTools.SetTransform(workspace.Root, ScenePath, id, position: position, scale: scale);

        TransformView transform = ReadTransform(workspace);
        Assert.Equal(new[] { 1.0, 2.0, 3.0 }, transform.Position);
        Assert.Equal(new[] { 0.0, 0.0, 0.0 }, transform.RotationDegrees);
        Assert.Equal(new[] { 2.0, 2.0, 2.0 }, transform.Scale);
    }

    [Fact]
    public void SetTransformRejectsNonFiniteAndWrongLength()
    {
        using TempWorkspace workspace = new();
        string id = CreateSceneWithObject(workspace, "mesh");

        double[] notFinite = new[] { double.NaN, 0.0, 0.0 };
        double[] tooShort = new[] { 1.0, 2.0 };

        Assert.Throws<McpException>(
            () => SceneComponentTools.SetTransform(workspace.Root, ScenePath, id, position: notFinite));
        Assert.Throws<McpException>(
            () => SceneComponentTools.SetTransform(workspace.Root, ScenePath, id, rotationDegrees: tooShort));
        Assert.Equal(new[] { 0.0, 0.0, 0.0 }, ReadTransform(workspace).Position);
    }

    [Fact]
    public void AddComponentAddsScriptAndReplication()
    {
        using TempWorkspace workspace = new();
        string id = CreateSceneWithObject(workspace, "empty");

        SceneComponentTools.AddComponent(workspace.Root, ScenePath, id, "script");
        SceneObjectView updated = SceneComponentTools.AddComponent(
            workspace.Root,
            ScenePath,
            id,
            "network_replication");

        Assert.Equal(3, updated.Components.Count);
        SceneObjectView saved = SceneQueryTools.ReadScene(workspace.Root, ScenePath).Objects[0];
        Assert.IsType<ScriptView>(saved.Components[1]);
        NetworkReplicationView replication = Assert.IsType<NetworkReplicationView>(saved.Components[2]);
        Assert.True(replication.ReplicateTransform);
    }

    [Fact]
    public void AddComponentAddsAudioSourceAndListenerViews()
    {
        using TempWorkspace workspace = new();
        string id = CreateSceneWithObject(workspace, "empty");

        SceneComponentTools.AddComponent(workspace.Root, ScenePath, id, "audio_source");
        SceneObjectView saved = SceneQueryTools.ReadScene(workspace.Root, ScenePath).Objects[0];
        AudioSourceView source = Assert.IsType<AudioSourceView>(saved.Components[1]);
        Assert.Equal("", source.ClipAssetId);
        Assert.Equal(1.0, source.Volume);
        Assert.True(source.Spatial);
        Assert.Equal(128, source.Priority);

        string listenerId = SceneObjectTools.AddObject(workspace.Root, ScenePath, "Listener", "empty").Id;
        SceneComponentTools.AddComponent(workspace.Root, ScenePath, listenerId, "audio_listener");
        SceneObjectView listener = SceneQueryTools.ReadScene(workspace.Root, ScenePath).Objects[1];
        Assert.IsType<AudioListenerView>(listener.Components[1]);
    }

    [Fact]
    public void AddComponentRejectsDuplicateAndUnknownType()
    {
        using TempWorkspace workspace = new();
        string id = CreateSceneWithObject(workspace, "camera");

        McpException duplicate = Assert.Throws<McpException>(
            () => SceneComponentTools.AddComponent(workspace.Root, ScenePath, id, "camera"));
        Assert.Throws<McpException>(
            () => SceneComponentTools.AddComponent(workspace.Root, ScenePath, id, "particle_emitter"));

        Assert.Contains("already has a camera component", duplicate.Message);
        Assert.Equal(2, SceneQueryTools.ReadScene(workspace.Root, ScenePath).Objects[0].Components.Count);
    }

    [Fact]
    public void AddComponentAddsColliderThenRigidbody()
    {
        using TempWorkspace workspace = new();
        string id = CreateSceneWithObject(workspace, "empty");

        SceneComponentTools.AddComponent(workspace.Root, ScenePath, id, "capsule_collider");
        SceneComponentTools.AddComponent(workspace.Root, ScenePath, id, "rigidbody");

        SceneObjectView saved = SceneQueryTools.ReadScene(workspace.Root, ScenePath).Objects[0];
        CapsuleColliderView capsule = Assert.IsType<CapsuleColliderView>(saved.Components[1]);
        RigidbodyView rigidbody = Assert.IsType<RigidbodyView>(saved.Components[2]);
        Assert.Equal(0.5, capsule.Radius);
        Assert.Equal(1.0, capsule.Length);
        Assert.Equal(new[] { 0.0, 0.0, 0.0 }, capsule.Center);
        Assert.Equal(uint.MaxValue, capsule.CollidesWith);
        Assert.Equal("Dynamic", rigidbody.BodyType);
        Assert.Equal(1.0, rigidbody.Mass);
        Assert.True(rigidbody.UseGravity);
    }

    [Theory]
    [InlineData("box_collider", typeof(BoxColliderView))]
    [InlineData("sphere_collider", typeof(SphereColliderView))]
    public void AddComponentAddsEachColliderType(string type, Type expectedView)
    {
        using TempWorkspace workspace = new();
        string id = CreateSceneWithObject(workspace, "empty");

        SceneComponentTools.AddComponent(workspace.Root, ScenePath, id, type);

        SceneObjectView saved = SceneQueryTools.ReadScene(workspace.Root, ScenePath).Objects[0];
        Assert.IsType(expectedView, saved.Components[1]);
    }

    [Fact]
    public void AddComponentAdds2DColliderThenRigidbody()
    {
        using TempWorkspace workspace = new();
        string id = CreateSceneWithObject(workspace, "empty");

        SceneComponentTools.AddComponent(workspace.Root, ScenePath, id, "box_collider_2d");
        SceneComponentTools.AddComponent(workspace.Root, ScenePath, id, "rigidbody_2d");
        string coinId = SceneObjectTools.AddObject(workspace.Root, ScenePath, "Coin", "empty").Id;
        SceneComponentTools.AddComponent(workspace.Root, ScenePath, coinId, "circle_collider_2d");

        SceneView saved = SceneQueryTools.ReadScene(workspace.Root, ScenePath);
        BoxCollider2DView box = Assert.IsType<BoxCollider2DView>(saved.Objects[0].Components[1]);
        Rigidbody2DView rigidbody = Assert.IsType<Rigidbody2DView>(saved.Objects[0].Components[2]);
        CircleCollider2DView circle = Assert.IsType<CircleCollider2DView>(saved.Objects[1].Components[1]);
        Assert.Equal(new[] { 1.0, 1.0 }, box.Size);
        Assert.Equal(new[] { 0.0, 0.0 }, box.Offset);
        Assert.Equal(0.4, box.Friction);
        Assert.Equal("Dynamic", rigidbody.BodyType);
        Assert.Equal(1.0, rigidbody.GravityScale);
        Assert.Equal(0.5, circle.Radius);
    }

    [Fact]
    public void AddComponentRejectsMixed2DAnd3DPhysics()
    {
        using TempWorkspace workspace = new();
        string id = CreateSceneWithObject(workspace, "empty");
        SceneComponentTools.AddComponent(workspace.Root, ScenePath, id, "box_collider");

        McpException mixed = Assert.Throws<McpException>(
            () => SceneComponentTools.AddComponent(workspace.Root, ScenePath, id, "circle_collider_2d"));

        Assert.Contains("mixes 2D and 3D physics", mixed.Message);
    }

    [Fact]
    public void CameraViewShowsProjection()
    {
        using TempWorkspace workspace = new();
        CreateSceneWithObject(workspace, "camera");

        SceneObjectView saved = SceneQueryTools.ReadScene(workspace.Root, ScenePath).Objects[0];

        CameraView camera = Assert.IsType<CameraView>(saved.Components[1]);
        Assert.Equal("Perspective", camera.Projection);
        Assert.Equal(5.0, camera.OrthographicSize);
    }

    [Fact]
    public void AddComponentRejectsInvalidPhysicsSetups()
    {
        using TempWorkspace workspace = new();
        string id = CreateSceneWithObject(workspace, "empty");

        McpException noCollider = Assert.Throws<McpException>(
            () => SceneComponentTools.AddComponent(workspace.Root, ScenePath, id, "rigidbody"));
        SceneComponentTools.AddComponent(workspace.Root, ScenePath, id, "box_collider");
        McpException secondCollider = Assert.Throws<McpException>(
            () => SceneComponentTools.AddComponent(workspace.Root, ScenePath, id, "sphere_collider"));

        Assert.Contains("rigidbody but no collider", noCollider.Message);
        Assert.Contains("more than one collider", secondCollider.Message);
        Assert.Equal(2, SceneQueryTools.ReadScene(workspace.Root, ScenePath).Objects[0].Components.Count);
    }

    [Fact]
    public void MutatingInvalidSceneFailsWithoutWriting()
    {
        using TempWorkspace workspace = new();
        string invalidJson = "{ \"formatVersion\": 1, \"objects\": null }";
        workspace.WriteFile(ScenePath, invalidJson);

        McpException exception = Assert.Throws<McpException>(
            () => SceneObjectTools.AddObject(workspace.Root, ScenePath, "Thing", "mesh"));

        Assert.Contains("is invalid", exception.Message);
        Assert.Equal(invalidJson, File.ReadAllText(Path.Combine(workspace.DirectoryPath, ScenePath)));
    }

    private static string CreateSceneWithObject(TempWorkspace workspace, string kind)
    {
        SceneFileTools.CreateScene(workspace.Root, ScenePath, withStarterObjects: false);
        return SceneObjectTools.AddObject(workspace.Root, ScenePath, "Subject", kind).Id;
    }

    private static TransformView ReadTransform(TempWorkspace workspace)
    {
        SceneObjectView sceneObject = SceneQueryTools.ReadScene(workspace.Root, ScenePath).Objects[0];
        return Assert.IsType<TransformView>(sceneObject.Components[0]);
    }
}
