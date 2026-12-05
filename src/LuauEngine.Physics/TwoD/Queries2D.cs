using LuauEngine.Scene;

namespace LuauEngine.Physics.TwoD;

// raycast and overlap queries over the bodies as they stand after the last Sync or Step
internal sealed class Queries2D
{
    private readonly Body2DStore _store;

    public Queries2D(Body2DStore store)
    {
        _store = store;
    }

    public bool Raycast(Vec2 origin, Vec2 unitDirection, double maxDistance, uint layerMask, out RaycastHit2D hit)
    {
        Body2D? closestBody = null;
        double closestDistance = maxDistance;
        Vec2 closestNormal = Vec2.Zero;
        foreach (Body2D body in _store.Bodies)
        {
            if (body.Definition.IsTrigger || !IsInMask(body, layerMask))
            {
                continue;
            }

            bool isHit = Ray2D.TryHit(
                body.Definition.Shape,
                body.Center,
                origin,
                unitDirection,
                out double distance,
                out Vec2 normal);
            if (!isHit)
            {
                continue;
            }

            // ties keep the earlier body, which has the lower entity id
            bool isBeyondRange = distance > maxDistance;
            bool isNotCloser = closestBody != null && distance >= closestDistance;
            if (isBeyondRange || isNotCloser)
            {
                continue;
            }

            closestBody = body;
            closestDistance = distance;
            closestNormal = normal;
        }

        if (closestBody == null)
        {
            hit = default;
            return false;
        }

        Vec2 point = origin + (unitDirection * closestDistance);
        hit = new RaycastHit2D(closestBody.Entity, point.ToEngine(), closestNormal.ToEngine(), closestDistance);
        return true;
    }

    public IReadOnlyList<Entity> Overlap(Shape2D shape, Vec2 center, uint layerMask, bool includeTriggers)
    {
        Aabb2D queryBounds = shape.BoundsAt(center);
        List<Entity> found = new();
        foreach (Body2D body in _store.Bodies)
        {
            if (!IsInMask(body, layerMask))
            {
                continue;
            }

            if (body.Definition.IsTrigger && !includeTriggers)
            {
                continue;
            }

            if (!queryBounds.Overlaps(body.Bounds))
            {
                continue;
            }

            bool isOverlapping = Collision2D.TryCollide(shape, center, body.Definition.Shape, body.Center, out _);
            if (isOverlapping)
            {
                found.Add(body.Entity);
            }
        }

        return found;
    }

    private static bool IsInMask(Body2D body, uint layerMask)
    {
        uint layerBit = PairFilter2D.LayerBit(body.Definition.Layer);
        return (layerMask & layerBit) != 0;
    }
}
