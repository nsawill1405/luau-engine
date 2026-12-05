using LuauEngine.Physics.TwoD;
using LuauEngine.Scene;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class Physics2DSimulationTests
{
    private const double Slop = 0.01;
    private const double RestingTolerance = Slop * 2.0;

    [Fact]
    public void BoxFallsOntoFloorAndRestsDeterministically()
    {
        Physics2DTestScene first = new();
        Physics2DTestScene second = new();
        first.AddGround();
        second.AddGround();
        Entity firstBox = first.AddDynamicBox(new Vector2(0.3, 4.0));
        Entity secondBox = second.AddDynamicBox(new Vector2(0.3, 4.0));

        first.StepFor(3.0);
        second.StepFor(3.0);

        double penetration = 0.5 - first.YOf(firstBox);
        Assert.InRange(penetration, 0.0, RestingTolerance);
        Assert.Equal(first.TransformOf(firstBox).Position, second.TransformOf(secondBox).Position);
        Assert.Equal(0.3, first.TransformOf(firstBox).Position.X, 9);
    }

    [Fact]
    public void TransformZIsKeptWhilePhysicsMovesXY()
    {
        Physics2DTestScene scene = new();
        Entity box = scene.AddDynamicBox(new Vector2(0.0, 4.0));
        scene.TransformOf(box).Position = new Vector3(0.0, 4.0, 7.5);

        scene.StepFor(0.5);

        Assert.Equal(7.5, scene.TransformOf(box).Position.Z);
        Assert.True(scene.YOf(box) < 4.0);
    }

    [Fact]
    public void CircleRestsOnFloor()
    {
        Physics2DTestScene scene = new();
        scene.AddGround();
        Entity circle = scene.AddDynamicCircle(new Vector2(1.0, 3.0));

        scene.StepFor(3.0);

        double penetration = 0.5 - scene.YOf(circle);
        Assert.InRange(penetration, 0.0, RestingTolerance);
    }

    [Fact]
    public void StackOfThreeBoxesStaysStableForFiveSeconds()
    {
        Physics2DTestScene scene = new();
        scene.AddGround();
        Entity bottom = scene.AddDynamicBox(new Vector2(0.0, 0.5));
        Entity middle = scene.AddDynamicBox(new Vector2(0.05, 1.5));
        Entity top = scene.AddDynamicBox(new Vector2(-0.05, 2.5));

        scene.StepFor(5.0);

        Assert.InRange(scene.YOf(bottom), 0.5 - RestingTolerance, 0.5);
        Assert.InRange(scene.YOf(middle), 1.5 - (RestingTolerance * 2.0), 1.5);
        Assert.InRange(scene.YOf(top), 2.5 - (RestingTolerance * 3.0), 2.5);
        Assert.Equal(0.05, scene.TransformOf(middle).Position.X, 6);
        Assert.Equal(-0.05, scene.TransformOf(top).Position.X, 6);
        Assert.InRange(scene.Physics.GetLinearVelocity(top).Y, -0.01, 0.01);
    }

    [Fact]
    public void FrictionStopsASlidingBox()
    {
        Physics2DTestScene scene = new();
        scene.AddGround();
        Entity box = scene.AddDynamicBox(new Vector2(0.0, 0.5));
        scene.Physics.Sync(scene.World);
        scene.Physics.SetLinearVelocity(box, new Vector2(3.0, 0.0));

        scene.StepFor(2.0);

        // mu * g = 0.4 * 9.81, so 3 m/s stops after about 0.76 s and 1.15 m
        Assert.Equal(0.0, scene.Physics.GetLinearVelocity(box).X, 6);
        Assert.InRange(scene.TransformOf(box).Position.X, 1.0, 1.3);
    }

    [Fact]
    public void FrictionlessBoxKeepsSliding()
    {
        Physics2DTestScene scene = new();
        scene.AddGround(new BoxCollider2DComponent { Friction = 0.0 });
        Entity box = scene.AddDynamicBox(new Vector2(0.0, 0.5), new BoxCollider2DComponent { Friction = 0.0 });
        scene.Physics.Sync(scene.World);
        scene.Physics.SetLinearVelocity(box, new Vector2(3.0, 0.0));

        scene.StepFor(1.0);

        Assert.Equal(3.0, scene.Physics.GetLinearVelocity(box).X, 6);
    }

    [Fact]
    public void FullyBouncyBoxReturnsToRoughlyTheSameHeight()
    {
        Physics2DTestScene scene = new();
        scene.AddGround();
        Entity box = scene.AddDynamicBox(new Vector2(0.0, 3.0), new BoxCollider2DComponent { Bounciness = 1.0 });
        List<double> peaks = new();
        double previousVelocity = 0.0;

        for (int step = 0; step < Physics2DTestScene.StepsPerSecond * 6; step++)
        {
            scene.Physics.Step(scene.World, Physics2DTestScene.StepSeconds);
            double velocity = scene.Physics.GetLinearVelocity(box).Y;
            bool isPeak = previousVelocity > 0.0 && velocity <= 0.0;
            if (isPeak)
            {
                peaks.Add(scene.YOf(box));
            }

            previousVelocity = velocity;
        }

        Assert.True(peaks.Count >= 3, $"expected at least three bounces, saw {peaks.Count}");
        foreach (double peak in peaks)
        {
            Assert.InRange(peak, 2.6, 3.4);
        }
    }

    [Fact]
    public void KinematicPlatformCarriesBoxSideways()
    {
        Physics2DTestScene scene = new();
        Rigidbody2DComponent kinematic = new() { BodyType = RigidbodyType.Kinematic };
        BoxCollider2DComponent platformCollider = new() { Size = new Vector2(6.0, 0.5) };
        Entity platform = scene.AddBody(new Vector2(0.0, 0.0), platformCollider, kinematic);
        Entity box = scene.AddDynamicBox(new Vector2(0.0, 0.75));
        scene.StepFor(0.5);

        double speed = 1.0;
        for (int step = 0; step < Physics2DTestScene.StepsPerSecond * 2; step++)
        {
            TransformComponent platformTransform = scene.TransformOf(platform);
            double nextX = platformTransform.Position.X + (speed * Physics2DTestScene.StepSeconds);
            platformTransform.Position = new Vector3(nextX, 0.0, 0.0);
            scene.Physics.Step(scene.World, Physics2DTestScene.StepSeconds);
        }

        Assert.Equal(2.0, scene.TransformOf(platform).Position.X, 6);
        Assert.InRange(scene.TransformOf(box).Position.X, 1.7, 2.0);
        Assert.Equal(speed, scene.Physics.GetLinearVelocity(box).X, 3);
        Assert.Equal(speed, scene.Physics.GetLinearVelocity(platform).X, 6);
    }

    [Fact]
    public void KinematicPlatformLiftsBox()
    {
        Physics2DTestScene scene = new();
        Rigidbody2DComponent kinematic = new() { BodyType = RigidbodyType.Kinematic };
        BoxCollider2DComponent platformCollider = new() { Size = new Vector2(4.0, 0.5) };
        Entity platform = scene.AddBody(new Vector2(0.0, 0.0), platformCollider, kinematic);
        Entity box = scene.AddDynamicBox(new Vector2(0.0, 0.75));
        scene.StepFor(0.5);

        for (int step = 0; step < Physics2DTestScene.StepsPerSecond; step++)
        {
            TransformComponent platformTransform = scene.TransformOf(platform);
            double nextY = platformTransform.Position.Y + (2.0 * Physics2DTestScene.StepSeconds);
            platformTransform.Position = new Vector3(0.0, nextY, 0.0);
            scene.Physics.Step(scene.World, Physics2DTestScene.StepSeconds);
        }

        double boxBottom = scene.YOf(box) - 0.5;
        double platformTop = scene.YOf(platform) + 0.25;
        Assert.Equal(2.0, scene.YOf(platform), 6);
        Assert.InRange(platformTop - boxBottom, 0.0, 0.1);
    }

    [Fact]
    public void StaticBodiesNeverMoveAndSubstepsStillRest()
    {
        PhysicsSettings2D settings = PhysicsSettings2D.Default with { SubstepCount = 4 };
        Physics2DTestScene scene = new(settings);
        Entity ground = scene.AddGround();
        Entity box = scene.AddDynamicBox(new Vector2(0.0, 2.0));

        scene.StepFor(2.0);

        Assert.Equal(new Vector3(0.0, -0.5, 0.0), scene.TransformOf(ground).Position);
        Assert.InRange(0.5 - scene.YOf(box), 0.0, RestingTolerance);
    }

    [Fact]
    public void GravityScaleZeroFloats()
    {
        Physics2DTestScene scene = new();
        Rigidbody2DComponent floating = new() { GravityScale = 0.0 };
        Entity box = scene.AddBody(new Vector2(0.0, 3.0), new BoxCollider2DComponent(), floating);

        scene.StepFor(1.0);

        Assert.Equal(3.0, scene.YOf(box));
    }
}
