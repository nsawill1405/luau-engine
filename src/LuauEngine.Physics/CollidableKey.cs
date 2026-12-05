using BepuPhysics.Collidables;

namespace LuauEngine.Physics;

// body and static handles share the same integer space, so the mobility kind is part of the key
internal readonly record struct CollidableKey(bool IsStatic, int Handle)
{
    public static CollidableKey From(CollidableReference collidable)
    {
        bool isStatic = collidable.Mobility == CollidableMobility.Static;
        return new CollidableKey(isStatic, collidable.RawHandleValue);
    }
}
