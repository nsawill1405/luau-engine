using LuauEngine.Scene;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class PhysicsSyncTests
{
    private const uint AllLayers = uint.MaxValue;
    private const double Tolerance = 0.001;

    [Fact]
    public void SyncRemovesBodiesOfDestroyedEntities()
    {
        using PhysicsTestScene scene = new();
        Entity crate = scene.AddBox(Vector3.Zero, Vector3.One);
        scene.Physics.Sync(scene.World);
        bool hitBefore = RayDownHits(scene);

        scene.World.DestroyEntity(crate);
        scene.Physics.Sync(scene.World);

        Assert.True(hitBefore);
        Assert.False(RayDownHits(scene));
    }

    [Fact]
    public void SyncIsIdempotent()
    {
        using PhysicsTestScene scene = new();
        Entity sphere = scene.AddDynamicSphere(new Vector3(0.0, 2.0, 0.0));
        scene.Physics.Sync(scene.World);
        scene.Physics.SetLinearVelocity(sphere, new Vector3(1.0, 0.0, 0.0));

        scene.Physics.Sync(scene.World);
        scene.Physics.Sync(scene.World);

        Assert.Equal(new Vector3(1.0, 0.0, 0.0), scene.Physics.GetLinearVelocity(sphere));
    }

    [Fact]
    public void SyncRecreatesBodyWhenScaleChanges()
    {
        using PhysicsTestScene scene = new();
        Entity crate = scene.AddBox(Vector3.Zero, Vector3.One);
        scene.Physics.Sync(scene.World);
        double distanceBefore = RayDownDistance(scene);

        scene.TransformOf(crate).Scale = new Vector3(1.0, 4.0, 1.0);
        scene.Physics.Sync(scene.World);
        double distanceAfter = RayDownDistance(scene);

        Assert.InRange(distanceBefore, 9.5 - Tolerance, 9.5 + Tolerance);
        Assert.InRange(distanceAfter, 8.0 - Tolerance, 8.0 + Tolerance);
    }

    [Fact]
    public void SyncRejectsRigidbodyWithoutCollider()
    {
        using PhysicsTestScene scene = new();
        Entity entity = scene.World.CreateEntity();
        scene.World.AddComponent(entity, new TransformComponent());
        scene.World.AddComponent(entity, new RigidbodyComponent());

        Assert.Throws<InvalidOperationException>(() => scene.Physics.Sync(scene.World));
    }

    [Fact]
    public void ColliderCenterOffsetsBodyFromTransform()
    {
        using PhysicsTestScene scene = new();
        Entity crate = scene.AddBox(Vector3.Zero, Vector3.One);
        scene.World.GetComponent<BoxColliderComponent>(crate).Center = new Vector3(0.0, 1.0, 0.0);
        scene.TransformOf(crate).Scale = new Vector3(1.0, 2.0, 1.0);
        scene.Physics.Sync(scene.World);

        Assert.InRange(RayDownDistance(scene), 7.0 - Tolerance, 7.0 + Tolerance);
    }

    private static bool RayDownHits(PhysicsTestScene scene)
    {
        return scene.Physics.Raycast(new Vector3(0.0, 10.0, 0.0), new Vector3(0.0, -1.0, 0.0), 100.0, AllLayers, out _);
    }

    private static double RayDownDistance(PhysicsTestScene scene)
    {
        bool didHit = scene.Physics.Raycast(
            new Vector3(0.0, 10.0, 0.0),
            new Vector3(0.0, -1.0, 0.0),
            100.0,
            AllLayers,
            out LuauEngine.Physics.RaycastHit hit);
        Assert.True(didHit);
        return hit.Distance;
    }
}
