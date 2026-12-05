using LuauEngine.Scene;

namespace LuauEngine.Physics;

internal readonly record struct CollidableInfo(Entity Entity, int Layer, uint CollidesWith, bool IsTrigger)
{
    public bool CanInteractWith(CollidableInfo other)
    {
        bool acceptsOther = (CollidesWith & LayerBit(other.Layer)) != 0;
        bool otherAcceptsThis = (other.CollidesWith & LayerBit(Layer)) != 0;
        return acceptsOther && otherAcceptsThis;
    }

    public bool IsInMask(uint layerMask)
    {
        return (layerMask & LayerBit(Layer)) != 0;
    }

    private static uint LayerBit(int layer)
    {
        return 1u << layer;
    }
}
