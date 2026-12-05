using BepuPhysics.Collidables;
using LuauEngine.Scene;

namespace LuauEngine.Physics;

internal sealed class BodyRegistry
{
    private readonly Dictionary<Entity, PhysicsBody> _bodiesByEntity = new();
    private readonly Dictionary<CollidableKey, CollidableInfo> _collidables = new();
    private readonly Dictionary<int, BodyMotion> _motionByBodyHandle = new();

    public IReadOnlyCollection<PhysicsBody> Bodies => _bodiesByEntity.Values;

    public void Add(PhysicsBody body, BodyMotion motion)
    {
        _bodiesByEntity.Add(body.Entity, body);
        CollidableKey key = CollidableKey.From(body.Collidable);
        _collidables.Add(key, body.Definition.Collidable);
        if (body.Kind != BodyKind.Static)
        {
            _motionByBodyHandle.Add(body.BodyHandle.Value, motion);
        }
    }

    public void Remove(PhysicsBody body)
    {
        _bodiesByEntity.Remove(body.Entity);
        CollidableKey key = CollidableKey.From(body.Collidable);
        _collidables.Remove(key);
        if (body.Kind != BodyKind.Static)
        {
            _motionByBodyHandle.Remove(body.BodyHandle.Value);
        }
    }

    public bool TryGet(Entity entity, out PhysicsBody body)
    {
        return _bodiesByEntity.TryGetValue(entity, out body!);
    }

    public void SetMotion(PhysicsBody body, BodyMotion motion)
    {
        _motionByBodyHandle[body.BodyHandle.Value] = motion;
    }

    public BodyMotion GetMotion(int bodyHandle)
    {
        return _motionByBodyHandle[bodyHandle];
    }

    public CollidableInfo GetCollidable(CollidableReference collidable)
    {
        CollidableKey key = CollidableKey.From(collidable);
        return _collidables[key];
    }
}
