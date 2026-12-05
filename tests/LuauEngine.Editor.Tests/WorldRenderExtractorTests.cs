using LuauEngine.Editor.Core.Services;
using LuauEngine.Rendering;
using LuauEngine.Scene;
using Xunit;
using SceneVector3 = LuauEngine.Scene.Vector3;

namespace LuauEngine.Editor.Tests;

public sealed class WorldRenderExtractorTests
{
    private const int Width = 160;
    private const int Height = 90;

    [Fact]
    public void WorldAndDocumentExtractionMatch()
    {
        SceneDocument document = StarterSceneFactory.Create();
        SceneObjectId playerId = document.Objects[3].Id;
        SceneObject child = RenderTestScene.AddObject(document, "Child", new SceneVector3(0.0, 1.0, 0.0), playerId);
        child.AddComponent(new MeshRendererComponent());
        EcsWorld world = SceneWorldFactory.CreateWorld(document);

        RenderFrameRequest fromDocument = SceneRenderExtractor.Extract(document, null, null, Width, Height, false);
        RenderFrameRequest fromWorld = SceneRenderExtractor.Extract(world, null, null, Width, Height, false);

        Assert.Equal(fromDocument.Camera.View, fromWorld.Camera.View);
        Assert.Equal(fromDocument.Camera.Projection, fromWorld.Camera.Projection);
        Assert.Equal(WorldsOf(fromDocument.Items), WorldsOf(fromWorld.Items));
        Assert.Equal(fromDocument.Sprites.Count, fromWorld.Sprites.Count);
        Assert.Equal(fromDocument.Sprites[0].World, fromWorld.Sprites[0].World);
        Assert.Equal(fromDocument.Lights.Sun, fromWorld.Lights.Sun);
        Assert.Equal(fromDocument.Warnings, fromWorld.Warnings);
    }

    [Fact]
    public void RunningWorldChangesShowInTheNextExtraction()
    {
        SceneDocument document = new();
        SceneObject crate = RenderTestScene.AddObject(document, "Crate", SceneVector3.Zero);
        crate.AddComponent(new MeshRendererComponent());
        EcsWorld world = SceneWorldFactory.CreateWorld(document);
        Entity entity = world.Query<MeshRendererComponent>().Single().Entity;

        world.GetComponent<TransformComponent>(entity).Position = new SceneVector3(2.0, 0.0, 0.0);
        RenderFrameRequest request = SceneRenderExtractor.Extract(world, null, null, Width, Height, false);

        Assert.Equal(2f, Assert.Single(request.Items).World.Translation.X);
    }

    [Fact]
    public void UnnamedRuntimeEntitiesWarnWithTheirId()
    {
        EcsWorld world = new();
        Entity entity = world.CreateEntity();
        world.AddComponent(entity, new TransformComponent());
        world.AddComponent(entity, new MeshRendererComponent());

        RenderFrameRequest request = SceneRenderExtractor.Extract(world, null, null, Width, Height, false);

        Assert.Contains("'Entity " + entity.Id + "' has no mesh asset", Assert.Single(request.Warnings));
    }

    [Fact]
    public void ParentCycleThrowsInvalidOperation()
    {
        EcsWorld world = new();
        Entity first = world.CreateEntity();
        Entity second = world.CreateEntity();
        world.AddComponent(first, new HierarchyComponent(second));
        world.AddComponent(second, new HierarchyComponent(first));

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
            () => SceneRenderExtractor.Extract(world, null, null, Width, Height, false));

        Assert.Contains("its own ancestor", exception.Message);
    }

    private static List<System.Numerics.Matrix4x4> WorldsOf(IReadOnlyList<RenderItem> items)
    {
        List<System.Numerics.Matrix4x4> worlds = new();
        foreach (RenderItem item in items)
        {
            worlds.Add(item.World);
        }

        return worlds;
    }
}
