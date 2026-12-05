namespace LuauEngine.Physics.TwoD;

// the same rules as the 3D narrow phase: both layer masks must agree, and a pair needs a dynamic body or a trigger
internal static class PairFilter2D
{
    public static bool LayersAllow(Body2D first, Body2D second)
    {
        bool firstAcceptsSecond = (first.Definition.CollidesWith & LayerBit(second.Definition.Layer)) != 0;
        bool secondAcceptsFirst = (second.Definition.CollidesWith & LayerBit(first.Definition.Layer)) != 0;
        return firstAcceptsSecond && secondAcceptsFirst;
    }

    public static bool CanInteract(Body2D first, Body2D second)
    {
        if (!LayersAllow(first, second))
        {
            return false;
        }

        bool hasDynamic = first.IsDynamic || second.IsDynamic;
        bool hasTrigger = first.Definition.IsTrigger || second.Definition.IsTrigger;
        return hasDynamic || hasTrigger;
    }

    public static uint LayerBit(int layer)
    {
        return 1u << layer;
    }
}
