using BepuPhysics;
using BepuPhysics.Collidables;
using BepuPhysics.Trees;
using NumericsVector3 = System.Numerics.Vector3;

namespace LuauEngine.Physics;

internal struct ClosestRayHitHandler : IRayHitHandler
{
    private readonly BodyRegistry _registry;
    private readonly uint _layerMask;

    public ClosestRayHitHandler(BodyRegistry registry, uint layerMask)
    {
        _registry = registry;
        _layerMask = layerMask;
        HasHit = false;
        Distance = float.MaxValue;
        Normal = NumericsVector3.Zero;
        Collidable = default;
    }

    public bool HasHit { get; private set; }

    public float Distance { get; private set; }

    public NumericsVector3 Normal { get; private set; }

    public CollidableReference Collidable { get; private set; }

    public readonly bool AllowTest(CollidableReference collidable)
    {
        CollidableInfo info = _registry.GetCollidable(collidable);
        if (info.IsTrigger)
        {
            return false;
        }

        return info.IsInMask(_layerMask);
    }

    public readonly bool AllowTest(CollidableReference collidable, int childIndex)
    {
        return true;
    }

    public void OnRayHit(
        in RayData ray,
        ref float maximumT,
        float t,
        in NumericsVector3 normal,
        CollidableReference collidable,
        int childIndex)
    {
        if (t >= Distance)
        {
            return;
        }

        HasHit = true;
        Distance = t;
        Normal = NumericsVector3.Normalize(normal);
        Collidable = collidable;
        maximumT = t;
    }
}
