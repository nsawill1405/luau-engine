using LuauEngine.Mcp.Tools;
using LuauEngine.Mcp.Views;
using ModelContextProtocol;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class McpSceneToolTests
{
    private const string ScenePath = "levels/test.scene";

    [Fact]
    public void CreateThenReadReturnsStarterObjectsInOrder()
    {
        using TempWorkspace workspace = new();

        CreatedSceneResult created = SceneFileTools.CreateScene(workspace.Root, ScenePath, withStarterObjects: true);
        SceneView scene = SceneQueryTools.ReadScene(workspace.Root, ScenePath);

        Assert.Equal(ScenePath, created.Path);
        Assert.Equal(5, created.ObjectCount);
        List<string> names = scene.Objects.Select(sceneObject => sceneObject.Name).ToList();
        Assert.Equal(new[] { "Main Camera", "Sun", "Ground", "Player", "HUD" }, names);
        TransformView cameraTransform = Assert.IsType<TransformView>(scene.Objects[0].Components[0]);
        Assert.Equal(new[] { 0.0, 4.0, -8.0 }, cameraTransform.Position);
        Assert.IsType<CameraView>(scene.Objects[0].Components[1]);
        LightView light = Assert.IsType<LightView>(scene.Objects[1].Components[1]);
        Assert.Equal("Directional", light.Kind);
    }

    [Fact]
    public void CreateFailsWhenFileExists()
    {
        using TempWorkspace workspace = new();
        SceneFileTools.CreateScene(workspace.Root, ScenePath, withStarterObjects: false);

        McpException exception = Assert.Throws<McpException>(
            () => SceneFileTools.CreateScene(workspace.Root, ScenePath, withStarterObjects: true));

        Assert.Contains("already exists", exception.Message);
        Assert.Empty(SceneQueryTools.ReadScene(workspace.Root, ScenePath).Objects);
    }

    [Fact]
    public void AddObjectAddsTransformAndKindComponentUnderParent()
    {
        using TempWorkspace workspace = new();
        SceneFileTools.CreateScene(workspace.Root, ScenePath, withStarterObjects: false);
        string parentId = SceneObjectTools.AddObject(workspace.Root, ScenePath, "Group", "empty").Id;

        string lightId = SceneObjectTools.AddObject(workspace.Root, ScenePath, "Lamp", "light", parentId).Id;

        SceneView scene = SceneQueryTools.ReadScene(workspace.Root, ScenePath);
        SceneObjectView group = scene.Objects[0];
        SceneObjectView lamp = scene.Objects[1];
        Assert.Single(group.Components);
        Assert.Equal(lightId, lamp.Id);
        Assert.Equal(parentId, lamp.ParentId);
        Assert.IsType<TransformView>(lamp.Components[0]);
        Assert.IsType<LightView>(lamp.Components[1]);
    }

    [Fact]
    public void AddObjectRejectsUnknownKindAndMissingParent()
    {
        using TempWorkspace workspace = new();
        SceneFileTools.CreateScene(workspace.Root, ScenePath, withStarterObjects: false);
        string missingId = Guid.NewGuid().ToString();

        Assert.Throws<McpException>(() => SceneObjectTools.AddObject(workspace.Root, ScenePath, "Thing", "tree"));
        Assert.Throws<McpException>(
            () => SceneObjectTools.AddObject(workspace.Root, ScenePath, "Thing", "mesh", missingId));
        Assert.Empty(SceneQueryTools.ReadScene(workspace.Root, ScenePath).Objects);
    }

    [Fact]
    public void RemoveObjectRemovesDescendants()
    {
        using TempWorkspace workspace = new();
        SceneFileTools.CreateScene(workspace.Root, ScenePath, withStarterObjects: true);
        string parentId = SceneObjectTools.AddObject(workspace.Root, ScenePath, "Group", "empty").Id;
        string childId = SceneObjectTools.AddObject(workspace.Root, ScenePath, "Child", "mesh", parentId).Id;
        SceneObjectTools.AddObject(workspace.Root, ScenePath, "Grandchild", "sprite", childId);

        RemovedObjectsResult removed = SceneObjectTools.RemoveObject(workspace.Root, ScenePath, parentId);

        Assert.Equal(3, removed.RemovedCount);
        Assert.Equal(5, SceneQueryTools.ReadScene(workspace.Root, ScenePath).Objects.Count);
    }

    [Fact]
    public void RenameObjectWritesNameAndRejectsBlank()
    {
        using TempWorkspace workspace = new();
        SceneFileTools.CreateScene(workspace.Root, ScenePath, withStarterObjects: true);
        string cameraId = SceneQueryTools.ReadScene(workspace.Root, ScenePath).Objects[0].Id;

        SceneObjectTools.RenameObject(workspace.Root, ScenePath, cameraId, "Overview Camera");
        McpException exception = Assert.Throws<McpException>(
            () => SceneObjectTools.RenameObject(workspace.Root, ScenePath, cameraId, "   "));

        Assert.Contains("blank", exception.Message);
        Assert.Equal("Overview Camera", SceneQueryTools.ReadScene(workspace.Root, ScenePath).Objects[0].Name);
    }
}
