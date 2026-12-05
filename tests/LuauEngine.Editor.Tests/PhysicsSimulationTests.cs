using LuauEngine.Physics;
using LuauEngine.Scene;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class PhysicsSimulationTests
{
    private const double RestingTolerance = 0.01;
    private const double VelocityTolerance = 0.0001;

    [Fact]
    public void DroppedSphereSettlesOnGround()
    {
        using PhysicsTestScene scene = new();
        scene.AddGround();
        Entity sphere = scene.AddDynamicSphere(new Vector3(0.0, 3.0, 0.0));

        scene.StepFor(3.0);

        TransformComponent transform = scene.TransformOf(sphere);
        Assert.InRange(transform.Position.Y, 0.5 - RestingTolerance, 0.5 + RestingTolerance);
        Assert.True(double.IsFinite(transform.RotationDegrees.X));
        Assert.True(double.IsFinite(transform.RotationDegrees.Y));
        Assert.True(double.IsFinite(transform.RotationDegrees.Z));
    }

    [Fact]
    public void SimulationIsDeterministicAcrossWorlds()
    {
        Vector3 first = DropTiltedBox();
        Vector3 second = DropTiltedBox();

        Assert.Equal(first, second);
    }

    [Fact]
    public void BodyWithoutGravityStaysPut()
    {
        using PhysicsTestScene scene = new();
        Entity sphere = scene.AddSphere(new Vector3(1.0, 5.0, 2.0), new RigidbodyComponent { UseGravity = false });

        scene.StepFor(1.0);

        Assert.Equal(new Vector3(1.0, 5.0, 2.0), scene.TransformOf(sphere).Position);
    }

    [Fact]
    public void SetLinearVelocityMovesBodyByVelocityTimesTime()
    {
        using PhysicsTestScene scene = new();
        RigidbodyComponent rigidbody = new() { UseGravity = false, LinearDamping = 0.0 };
        Entity sphere = scene.AddSphere(Vector3.Zero, rigidbody);
        scene.Physics.Sync(scene.World);

        scene.Physics.SetLinearVelocity(sphere, new Vector3(2.0, 0.0, -1.0));
        scene.StepFor(1.0);

        Vector3 position = scene.TransformOf(sphere).Position;
        Assert.InRange(position.X, 2.0 - RestingTolerance, 2.0 + RestingTolerance);
        Assert.InRange(position.Y, -RestingTolerance, RestingTolerance);
        Assert.InRange(position.Z, -1.0 - RestingTolerance, -1.0 + RestingTolerance);
    }

    [Fact]
    public void ApplyImpulseChangesVelocityByImpulseOverMass()
    {
        using PhysicsTestScene scene = new();
        RigidbodyComponent rigidbody = new() { UseGravity = false, LinearDamping = 0.0, Mass = 4.0 };
        Entity sphere = scene.AddSphere(Vector3.Zero, rigidbody);
        scene.Physics.Sync(scene.World);

        scene.Physics.ApplyImpulse(sphere, new Vector3(8.0, 0.0, 2.0));
        scene.StepFor(0.5);

        Vector3 velocity = scene.Physics.GetLinearVelocity(sphere);
        Assert.InRange(velocity.X, 2.0 - VelocityTolerance, 2.0 + VelocityTolerance);
        Assert.InRange(velocity.Y, -VelocityTolerance, VelocityTolerance);
        Assert.InRange(velocity.Z, 0.5 - VelocityTolerance, 0.5 + VelocityTolerance);
    }

    [Fact]
    public void VelocityApiRejectsNonDynamicAndUnknownEntities()
    {
        using PhysicsTestScene scene = new();
        Entity ground = scene.AddGround();
        Entity kinematic = scene.AddBox(new Vector3(0.0, 2.0, 0.0), Vector3.One, KinematicBody());
        Entity unknown = scene.World.CreateEntity();
        scene.Physics.Sync(scene.World);

        Assert.Throws<InvalidOperationException>(() => scene.Physics.ApplyImpulse(ground, Vector3.One));
        Assert.Throws<InvalidOperationException>(() => scene.Physics.SetLinearVelocity(kinematic, Vector3.One));
        Assert.Throws<InvalidOperationException>(() => scene.Physics.GetLinearVelocity(unknown));
        Assert.Throws<InvalidOperationException>(() => scene.Physics.GetLinearVelocity(ground));
    }

    [Fact]
    public void KinematicBoxPushesRestingSphere()
    {
        using PhysicsTestScene scene = new();
        scene.AddGround();
        Entity sphere = scene.AddDynamicSphere(new Vector3(0.0, 0.5, 0.0));
        Entity pusher = scene.AddBox(new Vector3(-2.0, 0.5, 0.0), Vector3.One, KinematicBody());
        scene.StepFor(0.5);
        double restingX = scene.TransformOf(sphere).Position.X;

        TransformComponent pusherTransform = scene.TransformOf(pusher);
        const double pushSpeed = 2.0;
        for (int step = 0; step < PhysicsTestScene.StepsPerSecond * 2; step++)
        {
            Vector3 position = pusherTransform.Position;
            double nextX = position.X + (pushSpeed * PhysicsTestScene.StepSeconds);
            pusherTransform.Position = new Vector3(nextX, position.Y, position.Z);
            scene.Physics.Step(scene.World, PhysicsTestScene.StepSeconds);
        }

        double pushedX = scene.TransformOf(sphere).Position.X;
        Assert.InRange(restingX, -RestingTolerance, RestingTolerance);
        Assert.True(pushedX > pusherTransform.Position.X, $"sphere at {pushedX} should be ahead of the pusher");
        Assert.True(pushedX > 1.5, $"sphere only reached {pushedX}");
    }

    [Fact]
    public void ImpulseWakesSleepingBody()
    {
        using PhysicsTestScene scene = new();
        scene.AddGround();
        Entity sphere = scene.AddDynamicSphere(new Vector3(0.0, 0.5, 0.0));
        scene.StepFor(3.0);

        scene.Physics.ApplyImpulse(sphere, new Vector3(0.0, 5.0, 0.0));
        scene.StepFor(0.2);

        Assert.True(scene.TransformOf(sphere).Position.Y > 1.0);
    }

    [Fact]
    public void MovingDynamicTransformTeleportsBody()
    {
        using PhysicsTestScene scene = new();
        scene.AddGround();
        Entity sphere = scene.AddDynamicSphere(new Vector3(0.0, 0.5, 0.0));
        scene.StepFor(3.0);

        scene.TransformOf(sphere).Position = new Vector3(5.0, 0.5, 0.0);
        scene.StepFor(0.5);

        Vector3 position = scene.TransformOf(sphere).Position;
        Assert.InRange(position.X, 5.0 - RestingTolerance, 5.0 + RestingTolerance);
        Assert.InRange(position.Y, 0.5 - RestingTolerance, 0.5 + RestingTolerance);
    }

    [Fact]
    public void StepRejectsNonPositiveDelta()
    {
        using PhysicsTestScene scene = new();

        Assert.Throws<ArgumentOutOfRangeException>(() => scene.Physics.Step(scene.World, 0.0));
        Assert.Throws<ArgumentOutOfRangeException>(() => scene.Physics.Step(scene.World, double.NaN));
    }

    [Fact]
    public void SettingsRejectInvalidValues()
    {
        PhysicsSettings noIterations = PhysicsSettings.Default with { VelocityIterations = 0 };
        PhysicsSettings badGravity = new(new Vector3(0.0, double.NaN, 0.0));

        Assert.Throws<ArgumentException>(() => new PhysicsWorld(noIterations));
        Assert.Throws<ArgumentException>(() => new PhysicsWorld(badGravity));
    }

    private static RigidbodyComponent KinematicBody()
    {
        return new RigidbodyComponent { BodyType = RigidbodyType.Kinematic };
    }

    private static Vector3 DropTiltedBox()
    {
        using PhysicsTestScene scene = new();
        scene.AddGround();
        Entity box = scene.AddBox(new Vector3(0.0, 2.0, 0.0), Vector3.One, new RigidbodyComponent());
        scene.TransformOf(box).RotationDegrees = new Vector3(20.0, 10.0, 35.0);

        scene.StepFor(2.0);

        return scene.TransformOf(box).Position;
    }
}
