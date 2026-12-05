using LuauEngine.Physics.TwoD;
using LuauEngine.Scene;

namespace LuauEngine.Editor.Tests;

// builds small 2D worlds with a static ground box whose top edge sits at y = 0
internal sealed class Physics2DTestScene
{
    public const double StepSeconds = 1.0 / 60.0;
    public const int StepsPerSecond = 60;

    public Physics2DTestScene()
        : this(PhysicsSettings2D.Default)
    {
    }

    public Physics2DTestScene(PhysicsSettings2D settings)
    {
        World = new EcsWorld();
        Physics = new PhysicsWorld2D(settings);
    }

    public EcsWorld World { get; }

    public PhysicsWorld2D Physics { get; }

    public Entity AddGround(BoxCollider2DComponent? collider = null)
    {
        BoxCollider2DComponent ground = collider ?? new BoxCollider2DComponent();
        ground.Size = new Vector2(40.0, 1.0);
        return AddBody(new Vector2(0.0, -0.5), ground, rigidbody: null);
    }

    public Entity AddBody(Vector2 position, Collider2DComponent collider, Rigidbody2DComponent? rigidbody)
    {
        Entity entity = World.CreateEntity();
        Vector3 transformPosition = new(position.X, position.Y, 0.0);
        World.AddComponent(entity, new TransformComponent { Position = transformPosition });
        World.AddComponent(entity, collider);
        if (rigidbody != null)
        {
            World.AddComponent(entity, rigidbody);
        }

        return entity;
    }

    public Entity AddDynamicBox(Vector2 position, BoxCollider2DComponent? collider = null)
    {
        return AddBody(position, collider ?? new BoxCollider2DComponent(), new Rigidbody2DComponent());
    }

    public Entity AddDynamicCircle(Vector2 position, CircleCollider2DComponent? collider = null)
    {
        return AddBody(position, collider ?? new CircleCollider2DComponent(), new Rigidbody2DComponent());
    }

    public TransformComponent TransformOf(Entity entity)
    {
        return World.GetComponent<TransformComponent>(entity);
    }

    public double YOf(Entity entity)
    {
        return TransformOf(entity).Position.Y;
    }

    public void StepFor(double seconds)
    {
        int stepCount = (int)Math.Round(seconds * StepsPerSecond);
        for (int step = 0; step < stepCount; step++)
        {
            Physics.Step(World, StepSeconds);
        }
    }
}
