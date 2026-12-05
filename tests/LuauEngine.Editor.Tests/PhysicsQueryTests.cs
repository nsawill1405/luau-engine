using LuauEngine.Physics;
using LuauEngine.Scene;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class PhysicsQueryTests
{
    private const double Tolerance = 0.001;
    private const uint AllLayers = uint.MaxValue;
    private static readonly Vector3 Down = new(0.0, -1.0, 0.0);

    [Fact]
    public void RaycastDownHitsGroundTop()
    {
        using PhysicsTestScene scene = new();
        Entity ground = scene.AddGround();
        scene.Physics.Sync(scene.World);
        Vector3 origin = new(1.0, 5.0, 2.0);

        bool didHit = scene.Physics.Raycast(origin, Down, 100.0, AllLayers, out RaycastHit hit);

        Assert.True(didHit);
        Assert.Equal(ground, hit.Entity);
        Assert.InRange(hit.Distance, 5.0 - Tolerance, 5.0 + Tolerance);
        Assert.InRange(hit.Point.Y, -Tolerance, Tolerance);
        Assert.InRange(hit.Normal.X, -Tolerance, Tolerance);
        Assert.InRange(hit.Normal.Y, 1.0 - Tolerance, 1.0 + Tolerance);
        Assert.InRange(hit.Normal.Z, -Tolerance, Tolerance);
    }

    [Fact]
    public void RaycastReturnsClosestHit()
    {
        using PhysicsTestScene scene = new();
        scene.AddGround();
        Entity crate = scene.AddBox(new Vector3(0.0, 1.0, 0.0), Vector3.One);
        scene.Physics.Sync(scene.World);
        Vector3 origin = new(0.0, 5.0, 0.0);
        Vector3 longDown = new(0.0, -2.0, 0.0);

        bool didHit = scene.Physics.Raycast(origin, longDown, 100.0, AllLayers, out RaycastHit hit);

        Assert.True(didHit);
        Assert.Equal(crate, hit.Entity);
        Assert.InRange(hit.Distance, 3.5 - Tolerance, 3.5 + Tolerance);
    }

    [Fact]
    public void RaycastRespectsMaxDistanceAndLayerMask()
    {
        using PhysicsTestScene scene = new();
        scene.AddGround(layer: 3);
        scene.Physics.Sync(scene.World);
        Vector3 origin = new(0.0, 5.0, 0.0);

        bool hitsWithLayer = scene.Physics.Raycast(origin, Down, 100.0, 1u << 3, out _);
        bool hitsWithoutLayer = scene.Physics.Raycast(origin, Down, 100.0, ~(1u << 3), out RaycastHit missed);
        bool hitsTooShort = scene.Physics.Raycast(origin, Down, 4.0, AllLayers, out _);

        Assert.True(hitsWithLayer);
        Assert.False(hitsWithoutLayer);
        Assert.Equal(default, missed);
        Assert.False(hitsTooShort);
    }

    [Fact]
    public void RaycastIgnoresTriggers()
    {
        using PhysicsTestScene scene = new();
        Entity ground = scene.AddGround();
        scene.AddBox(new Vector3(0.0, 2.0, 0.0), new Vector3(2.0, 2.0, 2.0), isTrigger: true);
        scene.Physics.Sync(scene.World);
        Vector3 origin = new(0.0, 5.0, 0.0);

        bool didHit = scene.Physics.Raycast(origin, Down, 100.0, AllLayers, out RaycastHit hit);

        Assert.True(didHit);
        Assert.Equal(ground, hit.Entity);
    }

    [Fact]
    public void SphereOnLayerGroundIgnoresFallsThrough()
    {
        using PhysicsTestScene scene = new();
        scene.AddGround(layer: 0, collidesWith: ~(1u << 5));
        SphereColliderComponent collider = new() { Layer = 5 };
        Entity sphere = scene.AddSphere(new Vector3(0.0, 1.0, 0.0), new RigidbodyComponent(), collider);

        scene.StepFor(1.0);

        Assert.True(scene.TransformOf(sphere).Position.Y < -2.0);
    }

    [Fact]
    public void LayerFilterNeedsBothSidesToAgree()
    {
        using PhysicsTestScene scene = new();
        scene.AddGround(layer: 2);
        SphereColliderComponent collider = new() { Layer = 0, CollidesWith = ~(1u << 2) };
        Entity sphere = scene.AddSphere(new Vector3(0.0, 1.0, 0.0), new RigidbodyComponent(), collider);

        scene.StepFor(1.0);

        Assert.True(scene.TransformOf(sphere).Position.Y < -2.0);
    }
}
