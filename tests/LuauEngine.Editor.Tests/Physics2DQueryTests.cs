using LuauEngine.Physics.TwoD;
using LuauEngine.Scene;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class Physics2DQueryTests
{
    private const int Precision = 9;

    [Fact]
    public void RaycastReportsPointNormalAndDistance()
    {
        Physics2DTestScene scene = new();
        Entity ground = scene.AddGround();
        scene.Physics.Sync(scene.World);

        bool isHit = scene.Physics.Raycast(
            new Vector2(1.0, 5.0),
            new Vector2(0.0, -2.0),
            10.0,
            uint.MaxValue,
            out RaycastHit2D hit);

        Assert.True(isHit);
        Assert.Equal(ground, hit.Entity);
        Assert.Equal(5.0, hit.Distance, Precision);
        Assert.Equal(new Vector2(1.0, 0.0), hit.Point);
        Assert.Equal(new Vector2(0.0, 1.0), hit.Normal);
    }

    [Fact]
    public void RaycastHitsCircleSideAndPicksTheClosest()
    {
        Physics2DTestScene scene = new();
        CircleCollider2DComponent near = new() { Radius = 1.0 };
        CircleCollider2DComponent far = new() { Radius = 1.0 };
        scene.AddBody(new Vector2(10.0, 0.0), far, rigidbody: null);
        Entity nearCircle = scene.AddBody(new Vector2(5.0, 0.0), near, rigidbody: null);
        scene.Physics.Sync(scene.World);

        bool isHit = scene.Physics.Raycast(
            Vector2.Zero,
            new Vector2(1.0, 0.0),
            20.0,
            uint.MaxValue,
            out RaycastHit2D hit);

        Assert.True(isHit);
        Assert.Equal(nearCircle, hit.Entity);
        Assert.Equal(4.0, hit.Distance, Precision);
        Assert.Equal(new Vector2(-1.0, 0.0), hit.Normal);
    }

    [Fact]
    public void RaycastRespectsLayerMaskRangeAndIgnoresTriggers()
    {
        Physics2DTestScene scene = new();
        BoxCollider2DComponent trigger = new() { IsTrigger = true };
        BoxCollider2DComponent otherLayer = new() { Layer = 5 };
        scene.AddBody(new Vector2(0.0, 2.0), trigger, rigidbody: null);
        scene.AddBody(new Vector2(0.0, 4.0), otherLayer, rigidbody: null);
        Entity target = scene.AddBody(new Vector2(0.0, 6.0), new BoxCollider2DComponent(), rigidbody: null);
        scene.Physics.Sync(scene.World);
        uint layerZeroOnly = 1u;

        bool isHit = scene.Physics.Raycast(
            Vector2.Zero,
            new Vector2(0.0, 1.0),
            20.0,
            layerZeroOnly,
            out RaycastHit2D hit);
        bool isHitWithinTwo = scene.Physics.Raycast(Vector2.Zero, new Vector2(0.0, 1.0), 2.0, uint.MaxValue, out _);

        Assert.True(isHit);
        Assert.Equal(target, hit.Entity);
        Assert.Equal(5.5, hit.Distance, Precision);
        Assert.False(isHitWithinTwo);
    }

    [Fact]
    public void RaycastRejectsBadArguments()
    {
        Physics2DTestScene scene = new();

        Assert.Throws<ArgumentException>(
            () => scene.Physics.Raycast(Vector2.Zero, Vector2.Zero, 1.0, uint.MaxValue, out _));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => scene.Physics.Raycast(Vector2.Zero, new Vector2(1.0, 0.0), 0.0, uint.MaxValue, out _));
    }

    [Fact]
    public void OverlapBoxFindsGroundUnderAFootprint()
    {
        Physics2DTestScene scene = new();
        Entity ground = scene.AddGround();
        BoxCollider2DComponent pickupCollider = new() { IsTrigger = true };
        Entity pickup = scene.AddBody(new Vector2(0.0, 0.5), pickupCollider, rigidbody: null);
        scene.Physics.Sync(scene.World);

        IReadOnlyList<Entity> solids = scene.Physics.OverlapBox(
            new Vector2(0.0, 0.0),
            new Vector2(0.5, 0.2),
            uint.MaxValue);
        IReadOnlyList<Entity> everything = scene.Physics.OverlapBox(
            new Vector2(0.0, 0.0),
            new Vector2(0.5, 0.2),
            uint.MaxValue,
            includeTriggers: true);
        IReadOnlyList<Entity> above = scene.Physics.OverlapBox(
            new Vector2(0.0, 3.0),
            new Vector2(0.5, 0.2),
            uint.MaxValue);

        Assert.Equal(new[] { ground }, solids);
        Assert.Equal(new[] { ground, pickup }, everything);
        Assert.Empty(above);
    }

    [Fact]
    public void OverlapCircleUsesRoundShapeAndLayerMask()
    {
        Physics2DTestScene scene = new();
        Entity box = scene.AddBody(new Vector2(0.0, 0.0), new BoxCollider2DComponent(), rigidbody: null);
        scene.AddBody(new Vector2(3.0, 0.0), new BoxCollider2DComponent { Layer = 4 }, rigidbody: null);
        scene.Physics.Sync(scene.World);

        IReadOnlyList<Entity> nearCorner = scene.Physics.OverlapCircle(new Vector2(0.7, 0.7), 0.25, uint.MaxValue);
        IReadOnlyList<Entity> touching = scene.Physics.OverlapCircle(new Vector2(0.6, 0.0), 0.25, uint.MaxValue);
        IReadOnlyList<Entity> masked = scene.Physics.OverlapCircle(new Vector2(3.0, 0.0), 1.0, 1u);

        Assert.Empty(nearCorner);
        Assert.Equal(new[] { box }, touching);
        Assert.Empty(masked);
    }

    [Fact]
    public void VelocityApiFollowsBodyTypes()
    {
        Physics2DTestScene scene = new();
        Entity ground = scene.AddGround();
        Rigidbody2DComponent heavy = new() { Mass = 2.0, GravityScale = 0.0 };
        Entity box = scene.AddBody(new Vector2(0.0, 5.0), new BoxCollider2DComponent(), heavy);
        Entity unsynced = scene.World.CreateEntity();
        scene.Physics.Sync(scene.World);

        scene.Physics.ApplyImpulse(box, new Vector2(4.0, 0.0));
        Vector2 afterImpulse = scene.Physics.GetLinearVelocity(box);

        Assert.Equal(new Vector2(2.0, 0.0), afterImpulse);
        Assert.Throws<InvalidOperationException>(() => scene.Physics.GetLinearVelocity(ground));
        Assert.Throws<InvalidOperationException>(() => scene.Physics.SetLinearVelocity(ground, Vector2.One));
        Assert.Throws<InvalidOperationException>(() => scene.Physics.GetLinearVelocity(unsynced));
        Assert.Throws<ArgumentException>(
            () => scene.Physics.SetLinearVelocity(box, new Vector2(double.NaN, 0.0)));
    }
}
