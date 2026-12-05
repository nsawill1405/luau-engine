using LuauEngine.Gameplay;
using LuauEngine.RunScene;
using LuauEngine.Runtime;
using LuauEngine.Scene;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class Physics2DGameSystemTests
{
    private const double FrameSeconds = 1.0 / 60.0;
    private const int TwoSecondsOfFrames = 120;
    private const int ScreenWidth = 640;
    private const int ScreenHeight = 480;
    private const double RestingTolerance = 0.02;

    [Fact]
    public void FallingBoxLandsThroughTheGameLoop()
    {
        Physics2DTestScene scene = new();
        scene.AddGround();
        Entity box = scene.AddDynamicBox(new Vector2(0.0, 3.0));
        PhysicsGameSystem2D physics = new(scene.Physics);
        GameLoop loop = new(scene.World, new IGameSystem[] { physics }, new InputState(), InputMap.Default);

        loop.Start();
        loop.Tick(FrameSeconds);
        double afterOneFrame = scene.YOf(box);
        for (int frame = 1; frame < TwoSecondsOfFrames; frame++)
        {
            loop.Tick(FrameSeconds);
        }

        loop.Stop();

        Assert.True(afterOneFrame < 3.0);
        Assert.Equal(TwoSecondsOfFrames, loop.Context.Time.FixedStepNumber);
        Assert.InRange(scene.YOf(box), 0.5 - RestingTolerance, 0.5);
    }

    [Fact]
    public void ScenePhysicsKindsDetectsEachKind()
    {
        Physics2DTestScene scene2D = new();
        scene2D.AddGround();
        using PhysicsTestScene scene3D = new();
        scene3D.AddGround();
        EcsWorld empty = new();

        Assert.True(ScenePhysicsKinds.Has2D(scene2D.World));
        Assert.False(ScenePhysicsKinds.Has3D(scene2D.World));
        Assert.True(ScenePhysicsKinds.Has3D(scene3D.World));
        Assert.False(ScenePhysicsKinds.Has2D(scene3D.World));
        Assert.False(ScenePhysicsKinds.Has2D(empty));
        Assert.False(ScenePhysicsKinds.Has3D(empty));
    }

    [Fact]
    public void SceneSimulationRuns2DPhysics()
    {
        Physics2DTestScene scene = new();
        scene.AddGround();
        Entity box = scene.AddDynamicBox(new Vector2(0.0, 3.0));

        SimulationResult result = SceneSimulation.Run(
            scene.World,
            null,
            InputScript.Empty,
            TwoSecondsOfFrames,
            60,
            ScreenWidth,
            ScreenHeight);

        Assert.Empty(result.FailedSystems);
        Assert.InRange(scene.YOf(box), 0.5 - RestingTolerance, 0.5);
    }

    [Fact]
    public void SceneSimulationRunsBothKindsSideBySide()
    {
        Physics2DTestScene scene = new();
        scene.AddGround();
        Entity box2D = scene.AddDynamicBox(new Vector2(0.0, 3.0));
        Entity sphere3D = scene.World.CreateEntity();
        scene.World.AddComponent(sphere3D, new TransformComponent { Position = new Vector3(0.0, 3.0, 50.0) });
        scene.World.AddComponent(sphere3D, new SphereColliderComponent());
        scene.World.AddComponent(sphere3D, new RigidbodyComponent());

        SimulationResult result = SceneSimulation.Run(
            scene.World,
            null,
            InputScript.Empty,
            30,
            60,
            ScreenWidth,
            ScreenHeight);

        Assert.Empty(result.FailedSystems);
        Assert.True(scene.YOf(box2D) < 3.0);
        Assert.True(scene.YOf(sphere3D) < 3.0);
    }
}
