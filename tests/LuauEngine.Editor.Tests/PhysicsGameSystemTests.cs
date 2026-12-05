using LuauEngine.Gameplay;
using LuauEngine.Runtime;
using LuauEngine.Scene;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class PhysicsGameSystemTests
{
    private const double RestingTolerance = 0.01;
    private const double FrameSeconds = 1.0 / 60.0;
    private const int TwoSecondsOfFrames = 120;

    [Fact]
    public void FallingSphereLandsThroughTheGameLoop()
    {
        using PhysicsTestScene scene = new();
        scene.AddGround();
        Entity sphere = scene.AddDynamicSphere(new Vector3(0.0, 3.0, 0.0));
        PhysicsGameSystem physics = new(scene.Physics);
        GameLoop loop = new(scene.World, new IGameSystem[] { physics }, new InputState(), InputMap.Default);

        loop.Start();
        loop.Tick(FrameSeconds);
        double afterOneFrame = scene.TransformOf(sphere).Position.Y;
        for (int frame = 1; frame < TwoSecondsOfFrames; frame++)
        {
            loop.Tick(FrameSeconds);
        }

        loop.Stop();

        Assert.True(afterOneFrame < 3.0);
        Assert.Equal(TwoSecondsOfFrames, loop.Context.Time.FixedStepNumber);
        double restingY = scene.TransformOf(sphere).Position.Y;
        Assert.InRange(restingY, 0.5 - RestingTolerance, 0.5 + RestingTolerance);
    }
}
