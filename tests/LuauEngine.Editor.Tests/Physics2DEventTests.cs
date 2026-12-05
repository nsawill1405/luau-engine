using LuauEngine.Scene;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class Physics2DEventTests
{
    [Fact]
    public void ContactBeganOnceOnLandingAndEndedWhenDestroyed()
    {
        Physics2DTestScene scene = new();
        Entity ground = scene.AddGround();
        Entity box = scene.AddDynamicBox(new Vector2(0.0, 2.0));
        List<(Entity, Entity)> began = new();
        List<(Entity, Entity)> ended = new();
        scene.Physics.ContactBegan += (first, second) => began.Add((first, second));
        scene.Physics.ContactEnded += (first, second) => ended.Add((first, second));

        scene.StepFor(3.0);
        int endedBeforeDestroy = ended.Count;
        scene.World.DestroyEntity(box);
        scene.Physics.Step(scene.World, Physics2DTestScene.StepSeconds);

        Assert.Equal(new[] { (ground, box) }, began);
        Assert.Equal(0, endedBeforeDestroy);
        Assert.Equal(new[] { (ground, box) }, ended);
    }

    [Fact]
    public void RemovingTheColliderEndsTheContact()
    {
        Physics2DTestScene scene = new();
        Entity ground = scene.AddGround();
        Entity box = scene.AddDynamicBox(new Vector2(0.0, 0.5));
        List<(Entity, Entity)> ended = new();
        scene.Physics.ContactEnded += (first, second) => ended.Add((first, second));
        scene.StepFor(0.5);

        scene.World.DestroyEntity(ground);
        scene.Physics.Step(scene.World, Physics2DTestScene.StepSeconds);

        Assert.Equal(new[] { (ground, box) }, ended);
    }

    [Fact]
    public void TriggerReportsEnterAndExitWithoutSlowingBox()
    {
        Physics2DTestScene scene = new();
        BoxCollider2DComponent triggerCollider = new() { Size = new Vector2(2.0, 1.0), IsTrigger = true };
        Entity trigger = scene.AddBody(new Vector2(0.0, 5.0), triggerCollider, rigidbody: null);
        Entity box = scene.AddDynamicBox(new Vector2(0.0, 8.0));
        Entity freeFaller = scene.AddDynamicBox(new Vector2(10.0, 8.0));
        List<(Entity, Entity)> entered = new();
        List<(Entity, Entity)> exited = new();
        int contactCount = 0;
        scene.Physics.TriggerEntered += (first, second) => entered.Add((first, second));
        scene.Physics.TriggerExited += (first, second) => exited.Add((first, second));
        scene.Physics.ContactBegan += (_, _) => contactCount++;

        scene.StepFor(1.5);

        Assert.Equal(new[] { (trigger, box) }, entered);
        Assert.Equal(new[] { (trigger, box) }, exited);
        Assert.Equal(0, contactCount);
        Assert.Equal(scene.YOf(freeFaller), scene.YOf(box));
    }

    [Fact]
    public void LayerMasksFilterContacts()
    {
        Physics2DTestScene scene = new();
        Entity ground = scene.AddGround(new BoxCollider2DComponent { Layer = 2 });
        BoxCollider2DComponent ignoresGround = new() { CollidesWith = ~(1u << 2) };
        Entity ghost = scene.AddDynamicBox(new Vector2(-3.0, 2.0), ignoresGround);
        Entity solid = scene.AddDynamicBox(new Vector2(3.0, 2.0));
        List<(Entity, Entity)> began = new();
        scene.Physics.ContactBegan += (first, second) => began.Add((first, second));

        scene.StepFor(1.5);

        Assert.True(scene.YOf(ghost) < -2.0);
        Assert.InRange(scene.YOf(solid), 0.48, 0.5);
        Assert.Equal(new[] { (ground, solid) }, began);
    }

    [Fact]
    public void OneSidedMaskIsEnoughToBlock()
    {
        Physics2DTestScene scene = new();
        scene.AddGround(new BoxCollider2DComponent { CollidesWith = 0u });
        Entity box = scene.AddDynamicBox(new Vector2(0.0, 2.0));

        scene.StepFor(1.5);

        Assert.True(scene.YOf(box) < -2.0);
    }
}
