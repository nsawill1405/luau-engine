using LuauEngine.Physics;
using LuauEngine.Scene;

namespace LuauEngine.Editor.Tests;

// builds small ECS worlds with a static ground box whose top face sits at y = 0
internal sealed class PhysicsTestScene : IDisposable
{
    public const double StepSeconds = 1.0 / 60.0;
    public const int StepsPerSecond = 60;

    public PhysicsTestScene()
    {
        World = new EcsWorld();
        Physics = new PhysicsWorld();
    }

    public EcsWorld World { get; }

    public PhysicsWorld Physics { get; }

    public Entity AddGround(int layer = 0, uint collidesWith = uint.MaxValue)
    {
        Entity ground = World.CreateEntity();
        World.AddComponent(ground, new TransformComponent { Position = new Vector3(0.0, -0.5, 0.0) });
        World.AddComponent(ground, new BoxColliderComponent
        {
            Size = new Vector3(20.0, 1.0, 20.0),
            Layer = layer,
            CollidesWith = collidesWith
        });
        return ground;
    }

    public Entity AddSphere(Vector3 position, RigidbodyComponent rigidbody, SphereColliderComponent? collider = null)
    {
        Entity sphere = World.CreateEntity();
        World.AddComponent(sphere, new TransformComponent { Position = position });
        World.AddComponent(sphere, collider ?? new SphereColliderComponent());
        World.AddComponent(sphere, rigidbody);
        return sphere;
    }

    public Entity AddDynamicSphere(Vector3 position)
    {
        return AddSphere(position, new RigidbodyComponent());
    }

    public Entity AddBox(Vector3 position, Vector3 size, RigidbodyComponent? rigidbody = null, bool isTrigger = false)
    {
        Entity box = World.CreateEntity();
        World.AddComponent(box, new TransformComponent { Position = position });
        World.AddComponent(box, new BoxColliderComponent { Size = size, IsTrigger = isTrigger });
        if (rigidbody != null)
        {
            World.AddComponent(box, rigidbody);
        }

        return box;
    }

    public TransformComponent TransformOf(Entity entity)
    {
        return World.GetComponent<TransformComponent>(entity);
    }

    public void StepFor(double seconds)
    {
        int stepCount = (int)Math.Round(seconds * StepsPerSecond);
        for (int step = 0; step < stepCount; step++)
        {
            Physics.Step(World, StepSeconds);
        }
    }

    public void Dispose()
    {
        Physics.Dispose();
    }
}
