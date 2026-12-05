using LuauEngine.Scene;
using Xunit;

namespace LuauEngine.Editor.Tests;

// the owner-authority kinematic override: forced entities ignore gravity and follow their
// transform instead of the solver, while unforced dynamic bodies simulate as usual
public sealed class PhysicsKinematicOverrideTests
{
    [Fact]
    public void OverriddenBodyDoesNotFallAndFollowsItsTransform()
    {
        using PhysicsTestScene scene = new();
        scene.AddGround();
        Entity forced = scene.AddDynamicSphere(new Vector3(0.0, 3.0, 0.0));
        Entity free = scene.AddDynamicSphere(new Vector3(5.0, 3.0, 0.0));
        scene.Physics.KinematicOverride = entity => entity == forced;

        scene.StepFor(1.0);

        Assert.Equal(3.0, scene.TransformOf(forced).Position.Y, 3);
        Assert.True(scene.TransformOf(free).Position.Y < 2.9, "the unforced sphere fell");

        // teleporting the transform carries the kinematic body along
        scene.TransformOf(forced).Position = new Vector3(0.0, 6.0, 0.0);
        scene.StepFor(0.2);
        Assert.Equal(6.0, scene.TransformOf(forced).Position.Y, 2);
    }

    [Fact]
    public void Overridden2DBodyDoesNotFallAndFollowsItsTransform()
    {
        Physics2DTestScene scene = new();
        scene.AddGround();
        Entity forced = scene.AddDynamicBox(new Vector2(0.0, 3.0));
        Entity free = scene.AddDynamicBox(new Vector2(5.0, 3.0));
        scene.Physics.KinematicOverride = entity => entity == forced;

        for (int step = 0; step < 60; step++)
        {
            scene.Physics.Sync(scene.World);
            scene.Physics.Step(scene.World, 1.0 / 60.0);
        }

        Assert.Equal(3.0, scene.YOf(forced), 2);
        Assert.True(scene.YOf(free) < 2.9, "the unforced 2D box fell");
    }

    [Fact]
    public void RemovingTheOverrideResumesDynamicSimulation()
    {
        using PhysicsTestScene scene = new();
        scene.AddGround();
        Entity sphere = scene.AddDynamicSphere(new Vector3(0.0, 3.0, 0.0));
        scene.Physics.KinematicOverride = entity => entity == sphere;
        scene.StepFor(0.5);
        Assert.Equal(3.0, scene.TransformOf(sphere).Position.Y, 3);

        scene.Physics.KinematicOverride = null;
        scene.StepFor(1.0);
        Assert.True(scene.TransformOf(sphere).Position.Y < 2.9, "the sphere falls again once the override lifts");
    }
}
