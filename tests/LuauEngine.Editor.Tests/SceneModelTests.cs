using LuauEngine.Scene;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class SceneModelTests
{
    [Fact]
    public void SceneRoundTripPreservesObjectsAndComponents()
    {
        var scene = new SceneDocument();
        var root = scene.CreateObject("Root");
        var child = scene.CreateObject("Camera", root.Id);
        child.AddComponent(new TransformComponent
        {
            Position = new Vector3(1.0, 2.0, 3.0),
            Scale = Vector3.One
        });
        child.AddComponent(new CameraComponent { FieldOfViewDegrees = 75.0 });
        child.AddComponent(new NetworkReplicationComponent
        {
            ReplicateTransform = true,
            AssignToJoiningPeer = true
        });

        var json = SceneSerializer.Serialize(scene);
        var roundTripped = SceneSerializer.Deserialize(json);

        Assert.Equal(2, roundTripped.Objects.Count);
        var roundTrippedChild = roundTripped.Objects[1];
        Assert.Equal("Camera", roundTrippedChild.Name);
        Assert.Equal(root.Id, roundTrippedChild.ParentId);
        Assert.Equal(3.0, roundTrippedChild.GetComponent<TransformComponent>()!.Position.Z);
        Assert.Equal(75.0, roundTrippedChild.GetComponent<CameraComponent>()!.FieldOfViewDegrees);
        Assert.True(roundTrippedChild.GetComponent<NetworkReplicationComponent>()!.ReplicateTransform);
        Assert.True(roundTrippedChild.GetComponent<NetworkReplicationComponent>()!.AssignToJoiningPeer);
    }

    [Fact]
    public void SceneDeserializerRejectsUnknownComponentFields()
    {
        var scene = new SceneDocument();
        var sceneObject = scene.CreateObject("Object");
        sceneObject.AddComponent(new TransformComponent());
        var json = SceneSerializer.Serialize(scene).Replace("scale", "unknownField", StringComparison.Ordinal);

        Assert.Throws<SceneSerializationException>(() => SceneSerializer.Deserialize(json));
    }

    [Fact]
    public void SceneDeserializerRejectsUnknownComponentTypes()
    {
        var scene = new SceneDocument();
        scene.CreateObject("Object");
        var json = SceneSerializer.Serialize(scene).Replace(
            "\"components\": []",
            "\"components\": [{ \"type\": \"unknown\", \"version\": 1, \"data\": {} }]",
            StringComparison.Ordinal);

        Assert.Throws<SceneSerializationException>(() => SceneSerializer.Deserialize(json));
    }


    [Fact]
    public void SceneValidatorRejectsNetworkSpawnComponents()
    {
        var scene = new SceneDocument();
        var sceneObject = scene.CreateObject("Spawned");
        sceneObject.AddComponent(new TransformComponent());
        sceneObject.AddComponent(new NetworkSpawnComponent("avatar"));

        Assert.Throws<SceneSerializationException>(() => SceneValidator.Validate(scene));
    }

    [Fact]
    public void SceneWorldFactoryMapsHierarchyAndClonesComponents()
    {
        var scene = new SceneDocument();
        var root = scene.CreateObject("Root");
        var child = scene.CreateObject("Mesh", root.Id);
        var transform = new TransformComponent { Position = new Vector3(4.0, 5.0, 6.0) };
        child.AddComponent(transform);

        var world = SceneWorldFactory.CreateWorld(scene);
        var entities = world.Query<NameComponent, TransformComponent>().ToList();

        Assert.Single(entities);
        var (entity, name, runtimeTransform) = entities[0];
        Assert.Equal("Mesh", name.Value);
        Assert.Equal(6.0, runtimeTransform.Position.Z);
        Assert.NotSame(transform, runtimeTransform);
        Assert.True(world.TryGetComponent(entity, out HierarchyComponent? hierarchy));
        Assert.Equal("Root", world.GetComponent<NameComponent>(hierarchy!.Parent).Value);
    }

    [Fact]
    public void EcsWorldQueriesAndDestroysEntities()
    {
        var world = new EcsWorld();
        var entity = world.CreateEntity();
        world.AddComponent(entity, new TransformComponent());
        world.AddComponent(entity, new CameraComponent());

        Assert.Single(world.Query<TransformComponent, CameraComponent>());

        world.DestroyEntity(entity);

        Assert.Empty(world.Entities);
        Assert.Empty(world.Query<TransformComponent>());
    }
}
