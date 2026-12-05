using LuauEngine.Physics;
using LuauEngine.Runtime;

namespace LuauEngine.Gameplay;

// steps the physics world once per fixed step; the caller owns and disposes the PhysicsWorld
public sealed class PhysicsGameSystem : IGameSystem
{
    private readonly PhysicsWorld _physics;

    public PhysicsGameSystem(PhysicsWorld physics)
    {
        ArgumentNullException.ThrowIfNull(physics);
        _physics = physics;
    }

    public PhysicsWorld Physics => _physics;

    public void Start(GameContext context)
    {
        _physics.Sync(context.World);
    }

    public void FixedUpdate(GameContext context, double fixedDeltaSeconds)
    {
        _physics.Step(context.World, fixedDeltaSeconds);
    }
}
