using LuauEngine.Scene;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class PhysicsEventTests
{
    [Fact]
    public void ContactBeganOnceOnLandingAndEndedWhenDestroyed()
    {
        using PhysicsTestScene scene = new();
        Entity ground = scene.AddGround();
        Entity sphere = scene.AddDynamicSphere(new Vector3(0.0, 2.0, 0.0));
        List<(Entity, Entity)> began = new();
        List<(Entity, Entity)> ended = new();
        scene.Physics.ContactBegan += (first, second) => began.Add((first, second));
        scene.Physics.ContactEnded += (first, second) => ended.Add((first, second));

        scene.StepFor(3.0);
        int endedBeforeDestroy = ended.Count;
        scene.World.DestroyEntity(sphere);
        scene.Physics.Step(scene.World, PhysicsTestScene.StepSeconds);

        Assert.Equal(new[] { (ground, sphere) }, began);
        Assert.Equal(0, endedBeforeDestroy);
        Assert.Equal(new[] { (ground, sphere) }, ended);
    }

    [Fact]
    public void TriggerReportsEnterAndExitWithoutSlowingSphere()
    {
        using PhysicsTestScene scene = new();
        Entity trigger = scene.AddBox(new Vector3(0.0, 5.0, 0.0), new Vector3(2.0, 1.0, 2.0), isTrigger: true);
        Entity sphere = scene.AddDynamicSphere(new Vector3(0.0, 8.0, 0.0));
        Entity freeFaller = scene.AddDynamicSphere(new Vector3(10.0, 8.0, 0.0));
        List<(Entity, Entity)> entered = new();
        List<(Entity, Entity)> exited = new();
        int contactCount = 0;
        scene.Physics.TriggerEntered += (first, second) => entered.Add((first, second));
        scene.Physics.TriggerExited += (first, second) => exited.Add((first, second));
        scene.Physics.ContactBegan += (_, _) => contactCount++;

        scene.StepFor(1.5);

        Assert.Equal(new[] { (trigger, sphere) }, entered);
        Assert.Equal(new[] { (trigger, sphere) }, exited);
        Assert.Equal(0, contactCount);
        Assert.Equal(scene.TransformOf(freeFaller).Position.Y, scene.TransformOf(sphere).Position.Y);
    }
}
