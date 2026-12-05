using LuauEngine.Physics;
using LuauEngine.Scene;

namespace LuauEngine.StackValidation;

internal static class BepuPhysicsValidation
{
    private const string Name = "Bepu physics";
    private const double StepSeconds = 1.0 / 60.0;
    private const int StepCount = 120;
    private const double SphereRadius = 0.5;
    private const double GroundTop = 0.0;
    private const double Tolerance = 0.05;

    public static ValidationResult Run()
    {
        EcsWorld world = new();
        Entity ground = world.CreateEntity();
        world.AddComponent(ground, new TransformComponent { Position = new Vector3(0.0, GroundTop - 0.5, 0.0) });
        world.AddComponent(ground, new BoxColliderComponent { Size = new Vector3(10.0, 1.0, 10.0) });

        Entity sphere = world.CreateEntity();
        TransformComponent sphereTransform = new() { Position = new Vector3(0.0, 2.0, 0.0) };
        world.AddComponent(sphere, sphereTransform);
        world.AddComponent(sphere, new SphereColliderComponent { Radius = SphereRadius });
        world.AddComponent(sphere, new RigidbodyComponent());

        using PhysicsWorld physics = new();
        for (int step = 0; step < StepCount; step++)
        {
            physics.Step(world, StepSeconds);
        }

        double expectedHeight = GroundTop + SphereRadius;
        double restingHeight = sphereTransform.Position.Y;
        bool passed = Math.Abs(restingHeight - expectedHeight) <= Tolerance;
        string details =
            $"sphere rests at y {restingHeight:0.###} after {StepCount} steps, expected {expectedHeight:0.###}";
        return passed
            ? ValidationResult.Pass(Name, details)
            : ValidationResult.Fail(Name, details);
    }
}
