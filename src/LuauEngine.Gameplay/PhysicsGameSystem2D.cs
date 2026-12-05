using LuauEngine.Physics.TwoD;
using LuauEngine.Runtime;

namespace LuauEngine.Gameplay;

// steps the 2D physics world once per fixed step
public sealed class PhysicsGameSystem2D : IGameSystem
{
    private readonly PhysicsWorld2D _physics;

    public PhysicsGameSystem2D(PhysicsWorld2D physics)
    {
        ArgumentNullException.ThrowIfNull(physics);
        _physics = physics;
    }

    public PhysicsWorld2D Physics => _physics;

    public void Start(GameContext context)
    {
        _physics.Sync(context.World);
    }

    public void FixedUpdate(GameContext context, double fixedDeltaSeconds)
    {
        _physics.Step(context.World, fixedDeltaSeconds);
    }
}
