using LuauEngine.Scene;
using Xunit;

namespace LuauEngine.Editor.Tests;

// a box whose centre hangs past the edge of a ledge only touches it on one side, so the contact is off-centre
public sealed class PhysicsFreezeRotationTests
{
    private const double TippedDegrees = 10.0;
    private const double UprightToleranceDegrees = 0.01;

    [Fact]
    public void OffCentreContactTipsAnUnfrozenBox()
    {
        using PhysicsTestScene scene = new();
        Entity box = AddOverhangingBox(scene, freezeRotation: false);

        scene.StepFor(1.0);

        Assert.True(
            LargestRotation(scene.TransformOf(box)) > TippedDegrees,
            "expected the box to tip, got " + scene.TransformOf(box).RotationDegrees);
    }

    [Fact]
    public void OffCentreContactNeverRotatesAFrozenBox()
    {
        using PhysicsTestScene scene = new();
        Entity box = AddOverhangingBox(scene, freezeRotation: true);

        scene.StepFor(1.0);

        TransformComponent transform = scene.TransformOf(box);
        Assert.True(
            LargestRotation(transform) < UprightToleranceDegrees,
            "expected the box to stay upright, got " + transform.RotationDegrees);
        // it still rests on the ledge rather than passing through it
        Assert.InRange(transform.Position.Y, 0.45, 0.55);
    }

    [Fact]
    public void FreezingATippingBoxRecreatesItWithoutSpin()
    {
        using PhysicsTestScene scene = new();
        Entity box = AddOverhangingBox(scene, freezeRotation: false);
        scene.StepFor(0.25);

        scene.World.GetComponent<RigidbodyComponent>(box).FreezeRotation = true;
        scene.Physics.Step(scene.World, PhysicsTestScene.StepSeconds);
        Vector3 frozenRotation = scene.TransformOf(box).RotationDegrees;
        string tipMessage = "expected the box to have started tipping, got " + frozenRotation;
        Assert.True(Math.Abs(frozenRotation.Z) > 1.0, tipMessage);
        scene.StepFor(0.5);

        Vector3 laterRotation = scene.TransformOf(box).RotationDegrees;
        Assert.Equal(frozenRotation.X, laterRotation.X, 3);
        Assert.Equal(frozenRotation.Y, laterRotation.Y, 3);
        Assert.Equal(frozenRotation.Z, laterRotation.Z, 3);
    }

    private static Entity AddOverhangingBox(PhysicsTestScene scene, bool freezeRotation)
    {
        // ledge spans x -1 to 1 with its top at y = 0
        scene.AddBox(new Vector3(0.0, -0.5, 0.0), new Vector3(2.0, 1.0, 2.0));
        RigidbodyComponent rigidbody = new() { FreezeRotation = freezeRotation };
        return scene.AddBox(new Vector3(1.3, 0.5, 0.0), new Vector3(1.0, 1.0, 1.0), rigidbody);
    }

    private static double LargestRotation(TransformComponent transform)
    {
        Vector3 rotation = transform.RotationDegrees;
        double x = Math.Abs(rotation.X);
        double y = Math.Abs(rotation.Y);
        double z = Math.Abs(rotation.Z);
        return Math.Max(x, Math.Max(y, z));
    }
}
